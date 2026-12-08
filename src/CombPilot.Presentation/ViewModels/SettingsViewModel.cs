// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CombPilot.Core;
using CombPilot.Core.Indexing;
using CombPilot.Core.Ocr;
using CombPilot.Core.Settings;
using CombPilot.Presentation.Services;

namespace CombPilot.Presentation.ViewModels;

/// <summary>State and commands for the Settings page.</summary>
public sealed partial class SettingsViewModel : ObservableObject, IStatusSource
{
    private readonly ISettingsStore _settings;
    private readonly IIndexStore _store;
    private readonly IDialogService _dialogs;
    private readonly IShellService _shell;
    private readonly IThemeService _theme;
    private readonly SearchViewModel _search;
    private readonly AppPaths _paths;
    private readonly bool _loading;

    public SettingsViewModel(
        ISettingsStore settings,
        IIndexStore store,
        IOcrService ocr,
        IDialogService dialogs,
        IShellService shell,
        IThemeService theme,
        SearchViewModel search,
        AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(ocr);
        _settings = settings;
        _store = store;
        _dialogs = dialogs;
        _shell = shell;
        _theme = theme;
        _search = search;
        _paths = paths;

        _loading = true;
        SelectedThemeIndex = (int)settings.Current.Theme;
        UseOcr = settings.Current.UseOcr;
        UpdateIndexOnStart = settings.Current.UpdateIndexOnStart;
        _loading = false;

        IsOcrAvailable = ocr.IsAvailable;
        OcrStatusText = ocr.IsAvailable
            ? $"Windows text recognition is available ({ocr.LanguageName})."
            : "Windows text recognition isn't available because no OCR language is installed. Add one in Settings > Time & language > Language & region.";
        RefreshStorage();
    }

    public string LogsFolder => _paths.LogsDirectory;

    public string IndexFolder => _paths.IndexDirectory;

    public bool IsOcrAvailable { get; }

    public string OcrStatusText { get; }

    [ObservableProperty]
    public partial int SelectedThemeIndex { get; set; }

    [ObservableProperty]
    public partial bool UseOcr { get; set; }

    [ObservableProperty]
    public partial bool UpdateIndexOnStart { get; set; }

    [ObservableProperty]
    public partial string StorageText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus), nameof(StatusSeverity), nameof(StatusTitle), nameof(StatusText))]
    public partial StatusMessage? Status { get; private set; }

    public bool HasStatus => Status is not null;

    public StatusSeverity StatusSeverity => Status?.Severity ?? StatusSeverity.Informational;

    public string StatusTitle => Status?.Title ?? string.Empty;

    public string StatusText => Status?.Message ?? string.Empty;

    partial void OnSelectedThemeIndexChanged(int value)
    {
        var theme = Enum.IsDefined((AppTheme)value) ? (AppTheme)value : AppTheme.System;
        _theme.Apply(theme);
        if (!_loading)
        {
            _settings.Save(_settings.Current with { Theme = theme });
        }
    }

    partial void OnUseOcrChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        _settings.Save(_settings.Current with { UseOcr = value });
        Status = value
            ? new StatusMessage(StatusSeverity.Informational, "Text recognition turned on", "Scanned documents and images are read the next time you update the index.")
            : null;
    }

    partial void OnUpdateIndexOnStartChanged(bool value)
    {
        if (!_loading)
        {
            _settings.Save(_settings.Current with { UpdateIndexOnStart = value });
        }
    }

    public void RefreshStorage()
    {
        var bytes = _store.TotalSize();
        StorageText = bytes == 0
            ? "No search indexes are stored."
            : string.Create(CultureInfo.CurrentCulture, $"Search indexes use {bytes / (1024.0 * 1024.0):0.0} MB, encrypted for your Windows account.");
    }

    [RelayCommand]
    private async Task DeleteIndexesAsync()
    {
        var confirmed = await _dialogs.ConfirmAsync(
            "Delete all search indexes?",
            "The extracted text of every indexed folder is deleted from this computer. Your documents are not affected. You can index a folder again at any time.",
            "Delete").ConfigureAwait(true);
        if (!confirmed)
        {
            return;
        }

        try
        {
            _store.DeleteAll();
            _search.ResetIndex();
            Status = new StatusMessage(StatusSeverity.Success, "Search indexes deleted", "No extracted text is stored on this computer any more.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = new StatusMessage(StatusSeverity.Error, "Some index files could not be deleted", ex.Message);
        }

        RefreshStorage();
    }

    [RelayCommand]
    private void OpenLogsFolder()
    {
        Directory.CreateDirectory(_paths.LogsDirectory);
        _shell.OpenFolder(_paths.LogsDirectory);
    }

    [RelayCommand]
    private void DismissStatus() => Status = null;
}

/// <summary>Information for the About page.</summary>
public sealed partial class AboutViewModel(INavigationService navigation) : ObservableObject
{
    public static string Version => AppInfo.Version;

    public static string ProductName => AppInfo.ProductName;

    [RelayCommand]
    private void OpenLicence() => navigation.ShowDocument(AppDocument.Licence);

    [RelayCommand]
    private void OpenNotice() => navigation.ShowDocument(AppDocument.Notice);

    [RelayCommand]
    private void OpenNotices() => navigation.ShowDocument(AppDocument.ThirdPartyNotices);

    [RelayCommand]
    private void OpenDependencies() => navigation.ShowDocument(AppDocument.Dependencies);

    [RelayCommand]
    private void OpenPrivacy() => navigation.ShowDocument(AppDocument.Privacy);
}
