// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using CombPilot.Core.Settings;

namespace CombPilot.Presentation.Services;

/// <summary>File pickers and dialogs, implemented by the UI layer.</summary>
public interface IDialogService
{
    Task<string?> PickFolderAsync();

    /// <summary>Asks where to save a CSV file; returns null when cancelled.</summary>
    Task<string?> PickCsvSaveLocationAsync(string suggestedName);

    /// <summary>Asks a question and returns true when the user chooses <paramref name="primaryButton"/>.</summary>
    Task<bool> ConfirmAsync(string title, string message, string primaryButton, string closeButton = "Cancel");

    /// <summary>Shows a read-only list (for example, files that could not be read).</summary>
    Task ShowListAsync(string title, string introduction, IReadOnlyList<string> items);
}

/// <summary>Opens documents, folders and web links using the Windows shell.</summary>
public interface IShellService
{
    /// <summary>Opens a supported document with its default app. Other file types are never started.</summary>
    void OpenDocument(string path);

    /// <summary>Opens File Explorer with the file selected.</summary>
    void RevealFile(string path);

    void OpenFolder(string path);

    void OpenUri(Uri uri);
}

/// <summary>In-app navigation that view models can request.</summary>
public interface INavigationService
{
    /// <summary>Shows a shipped document (licence, notices, privacy) in the in-app viewer.</summary>
    void ShowDocument(ViewModels.AppDocument document);

    void GoBack();
}

public interface IClipboardService
{
    void SetText(string text);
}

public interface IThemeService
{
    void Apply(AppTheme theme);
}

public enum StatusSeverity
{
    Informational,
    Success,
    Warning,
    Error,
}

/// <summary>A message shown in an InfoBar.</summary>
public sealed record StatusMessage(StatusSeverity Severity, string Title, string Message);

/// <summary>
/// Exposes a nullable <see cref="StatusMessage"/> as non-null properties for x:Bind. Generated x:Bind code does not
/// call binding functions when their argument is null, so binding to the message itself would leave a cleared InfoBar
/// on screen.
/// </summary>
public interface IStatusSource
{
    StatusMessage? Status { get; }

    bool HasStatus { get; }

    StatusSeverity StatusSeverity { get; }

    string StatusTitle { get; }

    string StatusText { get; }
}
