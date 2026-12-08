// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CombPilot.Core;
using CombPilot.Core.Documents;
using CombPilot.Core.Extraction;
using CombPilot.Core.Indexing;
using CombPilot.Core.Search;
using CombPilot.Core.Settings;
using CombPilot.Presentation.Services;

namespace CombPilot.Presentation.ViewModels;

/// <summary>State and commands for the Search page: the folder, its index, the query and the results.</summary>
public sealed partial class SearchViewModel : ObservableObject, IStatusSource
{
    private readonly ISettingsStore _settings;
    private readonly IIndexStore _store;
    private readonly IIndexer _indexer;
    private readonly ISearchEngine _engine;
    private readonly IDialogService _dialogs;
    private readonly IShellService _shell;
    private readonly IClipboardService _clipboard;
    private readonly TimeProvider _time;
    private DocumentIndex? _index;
    private SearchResults? _lastResults;
    private string _lastQuery = string.Empty;
    private readonly bool _loading;
    private bool _initialised;

    public SearchViewModel(
        ISettingsStore settings,
        IIndexStore store,
        IIndexer indexer,
        ISearchEngine engine,
        IDialogService dialogs,
        IShellService shell,
        IClipboardService clipboard,
        TimeProvider time)
    {
        _settings = settings;
        _store = store;
        _indexer = indexer;
        _engine = engine;
        _dialogs = dialogs;
        _shell = shell;
        _clipboard = clipboard;
        _time = time;

        _loading = true;
        FolderPath = settings.Current.Folder;
        IncludeSubfolders = settings.Current.IncludeSubfolders;
        _loading = false;
    }

    public ObservableCollection<ResultItemViewModel> Results { get; } = [];

    public static IReadOnlyList<string> SearchModes { get; } = ["Exact phrase", "All of these words", "Any of these words"];

    public static IReadOnlyList<string> FileTypes { get; } = ["All file types", "PDF", "Word", "Excel", "PowerPoint", "Text and web pages", "Images"];

    // ---- Folder and index -------------------------------------------------------------------------------------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFolder), nameof(FolderName), nameof(ShowChooseFolder))]
    [NotifyCanExecuteChangedFor(nameof(UpdateIndexCommand), nameof(RebuildIndexCommand))]
    public partial string? FolderPath { get; private set; }

    public bool HasFolder => !string.IsNullOrEmpty(FolderPath);

    public string FolderName => HasFolder ? Path.GetFileName(Path.TrimEndingDirectorySeparator(FolderPath!)) is { Length: > 0 } name ? name : FolderPath! : "No folder selected";

    public bool ShowChooseFolder => !HasFolder;

    [ObservableProperty]
    public partial bool IncludeSubfolders { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowIndexPrompt), nameof(CanSearch))]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand), nameof(ShowNotSearchableCommand))]
    public partial bool HasIndex { get; private set; }

    [ObservableProperty]
    public partial string IndexSummary { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string IndexUpdatedText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotSearchable))]
    [NotifyCanExecuteChangedFor(nameof(ShowNotSearchableCommand))]
    public partial int NotSearchableCount { get; private set; }

    public bool HasNotSearchable => NotSearchableCount > 0;

    public string NotSearchableText => NotSearchableCount == 1 ? "1 file has no searchable text" : $"{NotSearchableCount} files have no searchable text";

    /// <summary>The folder is chosen but has never been indexed.</summary>
    public bool ShowIndexPrompt => HasFolder && !HasIndex && !IsIndexing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowIndexPrompt), nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(ChooseFolderCommand), nameof(UpdateIndexCommand), nameof(RebuildIndexCommand))]
    public partial bool IsIndexing { get; private set; }

    public bool IsIdle => !IsIndexing;

    [ObservableProperty]
    public partial double IndexProgressValue { get; private set; }

    [ObservableProperty]
    public partial bool IsIndexProgressIndeterminate { get; private set; }

    [ObservableProperty]
    public partial string IndexProgressText { get; private set; } = string.Empty;

    // ---- Query -----------------------------------------------------------------------------------------------

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    public partial string QueryText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int SearchModeIndex { get; set; }

    [ObservableProperty]
    public partial int FileTypeIndex { get; set; }

    [ObservableProperty]
    public partial bool MatchCase { get; set; }

    [ObservableProperty]
    public partial bool WholeWords { get; set; }

    [ObservableProperty]
    public partial bool IncludeFileNames { get; set; } = true;

    public bool CanSearch => HasIndex;

    // ---- Results ---------------------------------------------------------------------------------------------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    public partial ResultItemViewModel? SelectedResult { get; set; }

    public bool HasSelection => SelectedResult is not null;

    [ObservableProperty]
    public partial string ResultsSummary { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowNoResults), nameof(ShowResults), nameof(ShowWelcome))]
    [NotifyCanExecuteChangedFor(nameof(ExportResultsCommand))]
    public partial bool HasSearched { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowNoResults), nameof(ShowResults))]
    [NotifyCanExecuteChangedFor(nameof(ExportResultsCommand))]
    public partial int ResultCount { get; private set; }

    public bool ShowResults => HasSearched && ResultCount > 0;

    public bool ShowNoResults => HasSearched && ResultCount == 0;

    public bool ShowWelcome => !HasSearched;

    [ObservableProperty]
    public partial bool IsSearching { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus), nameof(StatusSeverity), nameof(StatusTitle), nameof(StatusText))]
    public partial StatusMessage? Status { get; private set; }

    public bool HasStatus => Status is not null;

    public StatusSeverity StatusSeverity => Status?.Severity ?? StatusSeverity.Informational;

    public string StatusTitle => Status?.Title ?? string.Empty;

    public string StatusText => Status?.Message ?? string.Empty;

    // ---- Lifecycle -------------------------------------------------------------------------------------------

    /// <summary>Loads the saved index and, if enabled, looks for new and changed files. Safe to call repeatedly.</summary>
    public async Task InitializeAsync()
    {
        if (_initialised || !HasFolder)
        {
            return;
        }

        _initialised = true;
        if (!Directory.Exists(FolderPath))
        {
            Status = new StatusMessage(StatusSeverity.Warning, "Folder not found", $"'{FolderPath}' is not available. Choose the folder again, or check that OneDrive is running.");
            return;
        }

        IsIndexProgressIndeterminate = true;
        IndexProgressText = "Opening the index…";
        var index = await _store.LoadAsync(FolderPath!, CancellationToken.None).ConfigureAwait(true);
        SetIndex(index);
        IndexProgressText = string.Empty;
        IsIndexProgressIndeterminate = false;

        if (index is not null && _settings.Current.UpdateIndexOnStart && UpdateIndexCommand.CanExecute(null))
        {
            await UpdateIndexCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
    }

    /// <summary>Called when indexes are deleted from Settings.</summary>
    public void ResetIndex()
    {
        SetIndex(null);
        ClearResults();
    }

    partial void OnIncludeSubfoldersChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        _settings.Save(_settings.Current with { IncludeSubfolders = value });
        if (HasIndex && _index!.IncludeSubfolders != value)
        {
            Status = new StatusMessage(StatusSeverity.Informational, "Update the index to apply this change", value
                ? "Documents in subfolders are added when you update the index."
                : "Documents in subfolders are removed when you update the index.");
        }
    }

    // ---- Commands --------------------------------------------------------------------------------------------

    private bool CanChangeFolder() => !IsIndexing;

    [RelayCommand(CanExecute = nameof(CanChangeFolder))]
    private async Task ChooseFolderAsync()
    {
        var folder = await _dialogs.PickFolderAsync().ConfigureAwait(true);
        if (folder is null)
        {
            return;
        }

        folder = AppPaths.NormaliseFolder(folder);
        _settings.Save(_settings.Current with { Folder = folder });
        FolderPath = folder;
        Status = null;
        ClearResults();
        _initialised = true;

        SetIndex(await _store.LoadAsync(folder, CancellationToken.None).ConfigureAwait(true));
        if (_index is not null && UpdateIndexCommand.CanExecute(null))
        {
            await UpdateIndexCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
    }

    private bool CanUpdateIndex() => HasFolder && !IsIndexing;

    [RelayCommand(CanExecute = nameof(CanUpdateIndex), IncludeCancelCommand = true)]
    private Task UpdateIndexAsync(CancellationToken cancellationToken) => RunIndexAsync(rebuild: false, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanUpdateIndex))]
    private async Task RebuildIndexAsync()
    {
        var confirmed = await _dialogs.ConfirmAsync(
            "Rebuild the index?",
            "Every document is read again, including OCR of scanned documents. This can take a while for large folders.",
            "Rebuild").ConfigureAwait(true);
        if (confirmed)
        {
            await RunIndexAsync(rebuild: true, CancellationToken.None).ConfigureAwait(true);
        }
    }

    private async Task RunIndexAsync(bool rebuild, CancellationToken cancellationToken)
    {
        var folder = FolderPath!;
        IsIndexing = true;
        IsIndexProgressIndeterminate = true;
        IndexProgressValue = 0;
        IndexProgressText = "Looking for documents…";
        Status = null;

        // Rebuild runs from a separate command, so link it to the update command's cancellation as well.
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _rebuildCancellation = rebuild ? linked : null;
        var progress = new Progress<IndexProgress>(OnIndexProgress);
        try
        {
            var settings = _settings.Current;
            var request = new IndexRequest(folder, IncludeSubfolders, new ExtractionOptions { UseOcr = settings.UseOcr }, rebuild);
            var result = await _indexer.UpdateAsync(request, progress, linked.Token).ConfigureAwait(true);
            SetIndex(result.Index);
            Status = DescribeOutcome(result);
            if (HasSearched && !string.IsNullOrWhiteSpace(_lastQuery))
            {
                await RunSearchAsync(_lastQuery).ConfigureAwait(true);
            }
        }
        catch (DirectoryNotFoundException)
        {
            Status = new StatusMessage(StatusSeverity.Error, "Folder not found", $"'{folder}' is not available. Choose the folder again, or check that OneDrive is running.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = new StatusMessage(StatusSeverity.Error, "The index could not be updated", ex.Message);
        }
        finally
        {
            _rebuildCancellation = null;
            IsIndexing = false;
            IsIndexProgressIndeterminate = false;
            IndexProgressText = string.Empty;
        }
    }

    private CancellationTokenSource? _rebuildCancellation;

    /// <summary>Stops the current index update or rebuild. Work already done is kept.</summary>
    [RelayCommand]
    private void CancelIndexing()
    {
        if (UpdateIndexCancelCommand.CanExecute(null))
        {
            UpdateIndexCancelCommand.Execute(null);
        }

        _rebuildCancellation?.Cancel();
    }

    private void OnIndexProgress(IndexProgress progress)
    {
        if (progress.ToRead == 0)
        {
            IsIndexProgressIndeterminate = true;
            IndexProgressText = $"Checking {progress.Total} documents…";
            return;
        }

        IsIndexProgressIndeterminate = false;
        IndexProgressValue = 100.0 * progress.Read / progress.ToRead;
        var current = progress.CurrentFile is null ? string.Empty : $" · {Path.GetFileName(progress.CurrentFile)}";
        IndexProgressText = $"Reading {progress.Read} of {progress.ToRead} new or changed documents{current}";
        if (progress.CloudProviderUnavailable)
        {
            Status = CloudUnavailableStatus;
        }
    }

    private static readonly StatusMessage CloudUnavailableStatus = new(
        StatusSeverity.Warning,
        "OneDrive isn't running",
        "Some documents are stored only in the cloud and couldn't be downloaded. Start OneDrive, then select Update index to read them.");

    private static StatusMessage? DescribeOutcome(IndexUpdateResult result)
    {
        if (result.CloudProviderUnavailable)
        {
            return CloudUnavailableStatus;
        }

        if (result.Cancelled)
        {
            return new StatusMessage(StatusSeverity.Informational, "Indexing stopped", $"{result.Read} documents were read and saved. Select Update index to continue.");
        }

        return result.Read == 0
            ? null
            : new StatusMessage(StatusSeverity.Success, "Index updated", $"{result.Read} new or changed documents were read in {FormatDuration(result.Elapsed)}.");
    }

    [RelayCommand(CanExecute = nameof(CanRunSearch))]
    private Task SearchAsync() => RunSearchAsync(QueryText);

    private bool CanRunSearch() => HasIndex && !string.IsNullOrWhiteSpace(QueryText);

    private async Task RunSearchAsync(string query)
    {
        if (_index is null)
        {
            return;
        }

        var options = new SearchOptions
        {
            Mode = (SearchMode)Math.Clamp(SearchModeIndex, 0, 2),
            MatchCase = MatchCase,
            WholeWords = WholeWords,
            IncludeFileNames = IncludeFileNames,
            Group = (DocumentGroup)Math.Clamp(FileTypeIndex, 0, Enum.GetValues<DocumentGroup>().Length - 1),
        };

        IsSearching = true;
        try
        {
            var index = _index;
            var results = await Task.Run(() => _engine.Search(index, query, options, CancellationToken.None)).ConfigureAwait(true);
            _lastResults = results;
            _lastQuery = query;
            Results.Clear();
            foreach (var hit in results.Hits)
            {
                Results.Add(new ResultItemViewModel(hit));
            }

            ResultCount = Results.Count;
            HasSearched = true;
            SelectedResult = Results.FirstOrDefault();
            ResultsSummary = DescribeResults(results);

            // Earlier confirmations and query errors no longer apply; warnings about the index (such as OneDrive) stay.
            if (Status is { Severity: StatusSeverity.Success or StatusSeverity.Error } || Status?.Title == CheckSearchTitle)
            {
                Status = null;
            }
        }
        catch (InvalidQueryException ex)
        {
            Status = new StatusMessage(StatusSeverity.Warning, CheckSearchTitle, ex.Message);
        }
        finally
        {
            IsSearching = false;
        }
    }

    private const string CheckSearchTitle = "Check your search";

    private static string DescribeResults(SearchResults results)
    {
        var files = results.Hits.Count == 1 ? "1 document" : $"{results.Hits.Count:N0} documents";
        var matches = results.TotalMatches == 1 ? "1 match" : $"{results.TotalMatches:N0} matches";
        var searched = $"{results.DocumentsSearched:N0} searched";
        return results.Hits.Count == 0
            ? (results.DocumentsSearched == 1 ? "1 document searched" : $"{results.DocumentsSearched:N0} documents searched")
            : $"{files} · {matches} · {searched}";
    }

    [RelayCommand]
    private void ClearSearch()
    {
        QueryText = string.Empty;
        ClearResults();
    }

    [RelayCommand]
    private void OpenResult(ResultItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        if (!File.Exists(item.FullPath))
        {
            Status = new StatusMessage(StatusSeverity.Warning, "File not found", $"'{item.FileName}' has been moved or deleted. Update the index.");
            return;
        }

        _shell.OpenDocument(item.FullPath);
    }

    [RelayCommand]
    private void RevealResult(ResultItemViewModel? item)
    {
        if (item is not null)
        {
            _shell.RevealFile(item.FullPath);
        }
    }

    [RelayCommand]
    private void CopyPath(ResultItemViewModel? item)
    {
        if (item is not null)
        {
            _clipboard.SetText(item.FullPath);
            Status = new StatusMessage(StatusSeverity.Success, "Path copied", item.FileName);
        }
    }

    private bool CanExport() => HasSearched && ResultCount > 0;

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportResultsAsync()
    {
        if (_lastResults is null)
        {
            return;
        }

        var stamp = _time.GetLocalNow().ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
        var path = await _dialogs.PickCsvSaveLocationAsync($"CombPilot-{stamp}-results.csv").ConfigureAwait(true);
        if (path is null)
        {
            return;
        }

        try
        {
            await using (var writer = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)))
            {
                CsvExporter.Write(writer, _lastQuery, _lastResults.Hits);
            }

            Status = new StatusMessage(StatusSeverity.Success, "Results exported", path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = new StatusMessage(StatusSeverity.Error, "The results could not be saved", ex.Message);
        }
    }

    private bool CanShowNotSearchable() => HasIndex && NotSearchableCount > 0;

    [RelayCommand(CanExecute = nameof(CanShowNotSearchable))]
    private Task ShowNotSearchableAsync()
    {
        var items = (_index?.Entries ?? [])
            .Where(e => !e.HasText)
            .OrderBy(e => e.RelativePath, StringComparer.CurrentCultureIgnoreCase)
            .Select(e => $"{e.RelativePath} — {Explain(e)}")
            .ToList();
        return _dialogs.ShowListAsync(
            "Files without searchable text",
            "These files are in the index but have no text CombPilot can search. Scanned documents can be read when text recognition (OCR) is on in Settings.",
            items);
    }

    internal static string Explain(IndexEntry entry) => entry.Error switch
    {
        ExtractionError.None => entry.Detail ?? "No text found.",
        ExtractionError.CloudProviderUnavailable => "Stored only in the cloud; OneDrive isn't running.",
        ExtractionError.CloudDownloadFailed => "OneDrive couldn't download it.",
        ExtractionError.PasswordProtected => "Password-protected.",
        ExtractionError.TooLarge => "Too large.",
        ExtractionError.Damaged => "Damaged or not a valid document.",
        ExtractionError.AccessDenied => "Access denied.",
        ExtractionError.NotFound => "No longer exists.",
        ExtractionError.TimedOut => "Took too long to read.",
        _ => entry.Detail ?? "Could not be read.",
    };

    [RelayCommand]
    private void DismissStatus() => Status = null;

    // ---- Helpers ---------------------------------------------------------------------------------------------

    private void SetIndex(DocumentIndex? index)
    {
        _index = index;
        HasIndex = index is not null;
        if (index is null)
        {
            IndexSummary = HasFolder ? "Not indexed yet" : string.Empty;
            IndexUpdatedText = string.Empty;
            NotSearchableCount = 0;
            OnPropertyChanged(nameof(NotSearchableText));
            return;
        }

        var stats = IndexStatistics.From(index);
        var parts = new List<string> { stats.Total == 1 ? "1 document" : $"{stats.Total:N0} documents" };
        if (stats.ByOcr > 0)
        {
            parts.Add($"{stats.ByOcr:N0} read by OCR");
        }

        IndexSummary = string.Join(" · ", parts);
        IndexUpdatedText = "Updated " + index.UpdatedUtc.ToLocalTime().ToString("d MMM yyyy, h:mm tt", CultureInfo.CurrentCulture);
        NotSearchableCount = stats.NotSearchable;
        OnPropertyChanged(nameof(NotSearchableText));
    }

    private void ClearResults()
    {
        Results.Clear();
        ResultCount = 0;
        HasSearched = false;
        SelectedResult = null;
        ResultsSummary = string.Empty;
        _lastResults = null;
        _lastQuery = string.Empty;
    }

    private static string FormatDuration(TimeSpan elapsed) =>
        elapsed.TotalMinutes >= 1 ? $"{(int)elapsed.TotalMinutes} min {elapsed.Seconds} s" : $"{Math.Max(1, (int)Math.Round(elapsed.TotalSeconds))} s";
}
