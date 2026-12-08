// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Logging.Abstractions;
using CombPilot.Core;
using CombPilot.Core.Extraction;
using CombPilot.Core.Indexing;
using CombPilot.Core.Search;
using CombPilot.Core.Settings;
using CombPilot.Presentation.Services;
using CombPilot.Presentation.ViewModels;

namespace CombPilot.Tests.Presentation;

public sealed class SearchViewModelTests : IDisposable
{
    private readonly TempDirectory _folder = new();
    private readonly TempDirectory _data = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeShell _shell = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly SettingsStore _settings;
    private readonly IndexStore _store;
    private readonly Indexer _indexer;

    public SearchViewModelTests()
    {
        var paths = new AppPaths(_data.Path);
        _settings = new SettingsStore(paths, NullLogger<SettingsStore>.Instance);
        _store = new IndexStore(paths, new WindowsDataProtector(), NullLogger<IndexStore>.Instance);
        _indexer = new Indexer(new ExtractionService(new FakeOcrService()), _store, TimeProvider.System, NullLogger<Indexer>.Instance);

        _folder.WriteText("letter one.txt", "Hello team,\nThe Phase 2\nReview is next Wednesday.");
        _folder.WriteText("plan.txt", "Phase 1 plan approval form.");
        _folder.WriteBytes("broken.docx", "not a zip"u8.ToArray());
    }

    public void Dispose()
    {
        _folder.Dispose();
        _data.Dispose();
    }

    private SearchViewModel Create() => new(_settings, _store, _indexer, new SearchEngine(), _dialogs, _shell, _clipboard, TimeProvider.System);

    private async Task<SearchViewModel> CreateIndexedAsync()
    {
        var vm = Create();
        _dialogs.FolderToPick = _folder.Path;
        await vm.ChooseFolderCommand.ExecuteAsync(null);
        await vm.UpdateIndexCommand.ExecuteAsync(null);
        return vm;
    }

    [Fact]
    public async Task ChoosingAFolder_SavesIt_AndPromptsForIndexing()
    {
        var vm = Create();
        Assert.True(vm.ShowChooseFolder);
        Assert.False(vm.SearchCommand.CanExecute(null));

        _dialogs.FolderToPick = _folder.Path + "\\";
        await vm.ChooseFolderCommand.ExecuteAsync(null);

        Assert.Equal(_folder.Path, vm.FolderPath);
        Assert.Equal(_folder.Path, _settings.Current.Folder);
        Assert.True(vm.ShowIndexPrompt);
        Assert.False(vm.HasIndex);
    }

    [Fact]
    public async Task UpdatingTheIndex_ShowsCounts()
    {
        var vm = await CreateIndexedAsync();

        Assert.True(vm.HasIndex);
        Assert.False(vm.ShowIndexPrompt);
        Assert.Equal("3 documents", vm.IndexSummary);
        Assert.Equal(1, vm.NotSearchableCount);
        Assert.Equal(StatusSeverity.Success, vm.Status?.Severity);
        Assert.StartsWith("Updated ", vm.IndexUpdatedText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Search_ListsMatchingDocuments_AndSelectsTheFirst()
    {
        var vm = await CreateIndexedAsync();
        vm.QueryText = "Phase 2 Review";

        await vm.SearchCommand.ExecuteAsync(null);

        var result = Assert.Single(vm.Results);
        Assert.Equal("letter one.txt", result.FileName);
        Assert.Equal("1 match", result.MatchText);
        Assert.Same(result, vm.SelectedResult);
        Assert.True(vm.ShowResults);
        Assert.StartsWith("1 document · 1 match · 3 searched", vm.ResultsSummary, StringComparison.Ordinal);
        Assert.Equal("Phase 2 Review", result.Preview.Text.Substring(result.Preview.Highlights[0].Start, result.Preview.Highlights[0].Length));
    }

    [Fact]
    public async Task Search_ClearsTheIndexUpdatedMessage()
    {
        var vm = await CreateIndexedAsync();
        Assert.Equal("Index updated", vm.Status?.Title);

        vm.QueryText = "plan";
        await vm.SearchCommand.ExecuteAsync(null);

        Assert.Null(vm.Status);
    }

    [Fact]
    public async Task Search_WithNoMatches_ShowsTheEmptyState()
    {
        var vm = await CreateIndexedAsync();
        vm.QueryText = "excursion";

        await vm.SearchCommand.ExecuteAsync(null);

        Assert.True(vm.ShowNoResults);
        Assert.False(vm.ExportResultsCommand.CanExecute(null));
    }

    [Fact]
    public async Task SearchOptions_AreApplied()
    {
        var vm = await CreateIndexedAsync();
        vm.QueryText = "phase";
        vm.MatchCase = true;

        await vm.SearchCommand.ExecuteAsync(null);
        Assert.Empty(vm.Results);

        vm.MatchCase = false;
        vm.SearchModeIndex = (int)SearchMode.AnyWord;
        vm.QueryText = "plan review";
        await vm.SearchCommand.ExecuteAsync(null);
        Assert.Equal(2, vm.Results.Count);
    }

    [Fact]
    public async Task Export_WritesCsv()
    {
        var vm = await CreateIndexedAsync();
        vm.QueryText = "Phase 2 Review";
        await vm.SearchCommand.ExecuteAsync(null);
        _dialogs.CsvPath = _data.Combine("out.csv");

        await vm.ExportResultsCommand.ExecuteAsync(null);

        var csv = File.ReadAllText(_dialogs.CsvPath);
        Assert.Contains("letter one.txt", csv, StringComparison.Ordinal);
        Assert.Equal(StatusSeverity.Success, vm.Status?.Severity);
    }

    [Fact]
    public async Task OpenRevealAndCopy_UseTheFullPath()
    {
        var vm = await CreateIndexedAsync();
        vm.QueryText = "plan";
        await vm.SearchCommand.ExecuteAsync(null);
        var item = vm.Results[0];

        vm.OpenResultCommand.Execute(item);
        vm.RevealResultCommand.Execute(item);
        vm.CopyPathCommand.Execute(item);

        var expected = Path.Combine(_folder.Path, "plan.txt");
        Assert.Equal(expected, _shell.Opened);
        Assert.Equal(expected, _shell.Revealed);
        Assert.Equal(expected, _clipboard.Text);
    }

    [Fact]
    public async Task OpeningAMovedFile_ShowsAWarning()
    {
        var vm = await CreateIndexedAsync();
        vm.QueryText = "plan";
        await vm.SearchCommand.ExecuteAsync(null);
        File.Delete(Path.Combine(_folder.Path, "plan.txt"));

        vm.OpenResultCommand.Execute(vm.Results[0]);

        Assert.Null(_shell.Opened);
        Assert.Equal("File not found", vm.Status?.Title);
    }

    [Fact]
    public async Task NotSearchableFiles_AreListedWithReasons()
    {
        var vm = await CreateIndexedAsync();

        await vm.ShowNotSearchableCommand.ExecuteAsync(null);

        Assert.Equal(["broken.docx — Damaged or not a valid document."], _dialogs.ListItems);
    }

    [Fact]
    public async Task Initialize_LoadsTheSavedIndex()
    {
        await CreateIndexedAsync();
        _settings.Save(_settings.Current with { UpdateIndexOnStart = false });

        var vm = Create();
        await vm.InitializeAsync();

        Assert.True(vm.HasIndex);
        Assert.Equal("3 documents", vm.IndexSummary);
    }

    [Fact]
    public async Task Initialize_WithMissingFolder_Warns()
    {
        _settings.Save(_settings.Current with { Folder = _folder.Combine("missing") });
        var vm = Create();

        await vm.InitializeAsync();

        Assert.Equal("Folder not found", vm.Status?.Title);
    }

    [Fact]
    public async Task ChangingSubfolderOption_AsksForAnUpdate()
    {
        var vm = await CreateIndexedAsync();
        vm.IncludeSubfolders = false;

        Assert.False(_settings.Current.IncludeSubfolders);
        Assert.Equal("Update the index to apply this change", vm.Status?.Title);
    }

    [Fact]
    public async Task ResetIndex_ClearsResults()
    {
        var vm = await CreateIndexedAsync();
        vm.QueryText = "plan";
        await vm.SearchCommand.ExecuteAsync(null);

        vm.ResetIndex();

        Assert.False(vm.HasIndex);
        Assert.Empty(vm.Results);
        Assert.True(vm.ShowIndexPrompt);
    }

    [Fact]
    public void Explain_GivesUserFriendlyReasons()
    {
        Assert.Equal("Stored only in the cloud; OneDrive isn't running.",
            SearchViewModel.Explain(new IndexEntry { RelativePath = "a.pdf", Error = ExtractionError.CloudProviderUnavailable }));
        Assert.Equal("Text recognition (OCR) is turned off in Settings.",
            SearchViewModel.Explain(new IndexEntry { RelativePath = "a.png", Detail = "Text recognition (OCR) is turned off in Settings." }));
    }
}

public sealed class SettingsViewModelTests : IDisposable
{
    private readonly TempDirectory _data = new();

    public void Dispose() => _data.Dispose();

    [Fact]
    public async Task Settings_AreSaved_AndIndexesCanBeDeleted()
    {
        var paths = new AppPaths(_data.Path);
        var settings = new SettingsStore(paths, NullLogger<SettingsStore>.Instance);
        var store = new IndexStore(paths, new WindowsDataProtector(), NullLogger<IndexStore>.Instance);
        await store.SaveAsync(Documents.Index(@"C:\Letters", Documents.Entry("a.txt", "text")), TestContext.Current.CancellationToken);
        var dialogs = new FakeDialogs { Confirm = true };
        var theme = new FakeTheme();
        var search = new SearchViewModel(settings, store, new Indexer(new ExtractionService(new FakeOcrService()), store, TimeProvider.System, NullLogger<Indexer>.Instance),
            new SearchEngine(), dialogs, new FakeShell(), new FakeClipboard(), TimeProvider.System);
        var vm = new SettingsViewModel(settings, store, new FakeOcrService(), dialogs, new FakeShell(), theme, search, paths);

        vm.SelectedThemeIndex = (int)AppTheme.Dark;
        vm.UseOcr = false;
        vm.UpdateIndexOnStart = false;
        Assert.Contains("MB", vm.StorageText, StringComparison.Ordinal);

        await vm.DeleteIndexesCommand.ExecuteAsync(null);

        Assert.Equal(AppTheme.Dark, settings.Current.Theme);
        Assert.Equal(AppTheme.Dark, theme.Applied);
        Assert.False(settings.Current.UseOcr);
        Assert.False(settings.Current.UpdateIndexOnStart);
        Assert.Equal(0, store.TotalSize());
        Assert.Equal("No search indexes are stored.", vm.StorageText);
    }
}

internal sealed class FakeDialogs : IDialogService
{
    public string? FolderToPick { get; set; }

    public string? CsvPath { get; set; }

    public bool Confirm { get; set; } = true;

    public IReadOnlyList<string> ListItems { get; private set; } = [];

    public Task<string?> PickFolderAsync() => Task.FromResult(FolderToPick);

    public Task<string?> PickCsvSaveLocationAsync(string suggestedName) => Task.FromResult(CsvPath);

    public Task<bool> ConfirmAsync(string title, string message, string primaryButton, string closeButton = "Cancel") => Task.FromResult(Confirm);

    public Task ShowListAsync(string title, string introduction, IReadOnlyList<string> items)
    {
        ListItems = items;
        return Task.CompletedTask;
    }
}

internal sealed class FakeShell : IShellService
{
    public string? Opened { get; private set; }

    public string? Revealed { get; private set; }

    public void OpenDocument(string path) => Opened = path;

    public void RevealFile(string path) => Revealed = path;

    public void OpenFolder(string path)
    {
    }

    public void OpenUri(Uri uri)
    {
    }
}

internal sealed class FakeClipboard : IClipboardService
{
    public string? Text { get; private set; }

    public void SetText(string text) => Text = text;
}

internal sealed class FakeTheme : IThemeService
{
    public AppTheme? Applied { get; private set; }

    public void Apply(AppTheme theme) => Applied = theme;
}
