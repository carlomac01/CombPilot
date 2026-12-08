// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using CombPilot.Core.Documents;
using CombPilot.Core.Settings;
using CombPilot.Presentation.Services;
using Windows.ApplicationModel.DataTransfer;

namespace CombPilot.App.Services;

/// <summary>Gives UI services access to the main window once it exists.</summary>
public sealed class WindowContext
{
    private MainWindow? _window;

    public MainWindow Window => _window ?? throw new InvalidOperationException("The main window has not been created.");

    public void Attach(MainWindow window) => _window = window;

    public XamlRoot XamlRoot => Window.Content.XamlRoot;

    public ElementTheme ActualTheme => ((FrameworkElement)Window.Content).ActualTheme;

    public void ShowFatalError(Exception exception)
    {
        if (_window is null)
        {
            return;
        }

        _window.DispatcherQueue.TryEnqueue(async () =>
        {
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Something went wrong",
                Content = "CombPilot hit an unexpected problem. Details were written to the log file. You can keep working, " +
                          "but consider restarting the app.\n\n" + exception.Message,
                CloseButtonText = "OK",
                DefaultButton = ContentDialogButton.Close,
                RequestedTheme = ActualTheme,
            };
            try
            {
                await dialog.ShowAsync();
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
                // Another dialog is already open; the log still has the details.
            }
        });
    }
}

public sealed class DialogService(WindowContext context) : IDialogService
{
    private Microsoft.UI.WindowId WindowId => context.Window.AppWindow.Id;

    public async Task<string?> PickFolderAsync()
    {
        var picker = new FolderPicker(WindowId) { SuggestedStartLocation = PickerLocationId.DocumentsLibrary, CommitButtonText = "Search this folder" };
        var result = await picker.PickSingleFolderAsync();
        return result?.Path;
    }

    public async Task<string?> PickCsvSaveLocationAsync(string suggestedName)
    {
        var picker = new FileSavePicker(WindowId)
        {
            SuggestedFileName = Path.GetFileNameWithoutExtension(suggestedName),
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            DefaultFileExtension = ".csv",
        };
        picker.FileTypeChoices.Add("CSV (comma-separated values)", [".csv"]);
        var result = await picker.PickSaveFileAsync();
        return result?.Path;
    }

    public async Task<bool> ConfirmAsync(string title, string message, string primaryButton, string closeButton = "Cancel")
    {
        var dialog = new ContentDialog
        {
            XamlRoot = context.XamlRoot,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = primaryButton,
            CloseButtonText = closeButton,
            DefaultButton = ContentDialogButton.Close,
            RequestedTheme = context.ActualTheme,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    public async Task ShowListAsync(string title, string introduction, IReadOnlyList<string> items)
    {
        var list = new ListView
        {
            ItemsSource = items,
            SelectionMode = ListViewSelectionMode.None,
            MaxHeight = 360,
            Margin = new Thickness(-12, 8, -12, 0),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(list, title);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(list, "ListDialogItems");

        var content = new StackPanel { Spacing = 4, MinWidth = 420 };
        content.Children.Add(new TextBlock { Text = introduction, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(list);

        var dialog = new ContentDialog
        {
            XamlRoot = context.XamlRoot,
            Title = title,
            Content = content,
            CloseButtonText = "Close",
            DefaultButton = ContentDialogButton.Close,
            RequestedTheme = context.ActualTheme,
        };
        await dialog.ShowAsync();
    }
}

public sealed class ShellService : IShellService
{
    public void OpenDocument(string path)
    {
        // Only document types CombPilot indexes are handed to the shell, so a renamed or planted executable is never run.
        if (!File.Exists(path) || !DocumentTypes.IsSupported(path))
        {
            return;
        }

        Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    public void RevealFile(string path)
    {
        if (!File.Exists(path))
        {
            OpenFolder(Path.GetDirectoryName(path) ?? path);
            return;
        }

        // File names cannot contain quotation marks, so this argument cannot be broken out of.
        Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = false });
    }

    public void OpenFolder(string path)
    {
        if (Directory.Exists(path))
        {
            var info = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
            info.ArgumentList.Add(path);
            Start(info);
        }
    }

    public void OpenUri(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("Only HTTPS links are opened.", nameof(uri));
        }

        Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    private static void Start(ProcessStartInfo info)
    {
        try
        {
            using var _ = Process.Start(info);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // No app is associated with the file type, or the user cancelled the "Open with" prompt.
        }
    }
}

public sealed class NavigationService(WindowContext context) : INavigationService
{
    public void ShowDocument(CombPilot.Presentation.ViewModels.AppDocument document) => context.Window.ShowDocument(document);

    public void GoBack() => context.Window.GoBack();
}

public sealed class ClipboardService : IClipboardService
{
    public void SetText(string text)
    {
        var package = new DataPackage { RequestedOperation = DataPackageOperation.Copy };
        package.SetText(text);
        Clipboard.SetContent(package);
        Clipboard.Flush();
    }
}

public sealed class ThemeService(WindowContext context) : IThemeService
{
    public void Apply(AppTheme theme)
    {
        if (context.Window.Content is FrameworkElement root)
        {
            root.RequestedTheme = theme switch
            {
                AppTheme.Light => ElementTheme.Light,
                AppTheme.Dark => ElementTheme.Dark,
                _ => ElementTheme.Default,
            };
            context.Window.UpdateTitleBarColors();
        }
    }
}
