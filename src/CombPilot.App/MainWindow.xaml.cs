// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using CombPilot.App.Services;
using CombPilot.App.Views;
using CombPilot.Presentation.ViewModels;
using Windows.Graphics;

namespace CombPilot.App;

public sealed partial class MainWindow : Window
{
    public const string SearchTag = "search";
    public const string SettingsTag = "settings";
    public const string AboutTag = "about";

    private readonly SearchViewModel _search;
    private bool _closeConfirmed;

    public MainWindow(WindowContext context, SearchViewModel search)
    {
        ArgumentNullException.ThrowIfNull(context);
        _search = search;
        InitializeComponent();
        context.Attach(this);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
        SystemBackdrop = new MicaBackdrop();

        ConfigureSize();
        ((FrameworkElement)Content).ActualThemeChanged += (_, _) => UpdateTitleBarColors();
        Activated += OnActivated;
        AppWindow.Closing += OnClosing;

        Navigation.SelectedItem = SearchNavItem;
    }

    /// <summary>Shows a shipped document in the in-app viewer; the About item stays selected.</summary>
    public void ShowDocument(AppDocument document)
    {
        if (!ReferenceEquals(Navigation.SelectedItem, AboutItem))
        {
            Navigation.SelectedItem = AboutItem;
        }

        ContentFrame.Navigate(typeof(DocumentPage), document, new DrillInNavigationTransitionInfo());
    }

    public void GoBack()
    {
        if (ContentFrame.CanGoBack)
        {
            ContentFrame.GoBack();
        }
        else
        {
            ContentFrame.Navigate(typeof(AboutPage));
        }
    }

    private NavigationViewItem AboutItem =>
        Navigation.FooterMenuItems.OfType<NavigationViewItem>().First(i => (string)i.Tag == AboutTag);

    /// <summary>Clicking About while reading a document returns to the About page.</summary>
    private void OnNavigationItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer is NavigationViewItem { Tag: AboutTag } && ContentFrame.CurrentSourcePageType == typeof(DocumentPage))
        {
            ContentFrame.Navigate(typeof(AboutPage), null, new EntranceNavigationTransitionInfo());
        }
    }

    /// <summary>In a narrow window the pane collapses to a floating menu button; keep page titles clear of it.</summary>
    private void OnNavigationDisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args) =>
        ContentFrame.Margin = args.DisplayMode == NavigationViewDisplayMode.Minimal ? new Thickness(0, 40, 0, 0) : new Thickness(0);

    /// <summary>Keeps the caption buttons legible in light, dark and high-contrast themes.</summary>
    public void UpdateTitleBarColors()
    {
        var titleBar = AppWindow.TitleBar;
        var dark = ((FrameworkElement)Content).ActualTheme == ElementTheme.Dark;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonForegroundColor = dark ? Colors.White : Colors.Black;
        titleBar.ButtonHoverForegroundColor = dark ? Colors.White : Colors.Black;
        titleBar.ButtonHoverBackgroundColor = dark ? Windows.UI.Color.FromArgb(0x15, 0xFF, 0xFF, 0xFF) : Windows.UI.Color.FromArgb(0x0F, 0x00, 0x00, 0x00);
        titleBar.ButtonPressedBackgroundColor = dark ? Windows.UI.Color.FromArgb(0x0B, 0xFF, 0xFF, 0xFF) : Windows.UI.Color.FromArgb(0x0A, 0x00, 0x00, 0x00);
        titleBar.ButtonInactiveForegroundColor = dark ? Windows.UI.Color.FromArgb(0x87, 0xFF, 0xFF, 0xFF) : Windows.UI.Color.FromArgb(0x72, 0x00, 0x00, 0x00);
    }

    private void ConfigureSize()
    {
        var scale = AppWindow.Id.Value == 0 ? 1.0 : GetScale();
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(540 * scale);
            presenter.PreferredMinimumHeight = (int)(560 * scale);
        }

        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var width = Math.Min((int)(1280 * scale), workArea.Width);
        var height = Math.Min((int)(860 * scale), workArea.Height);
        AppWindow.MoveAndResize(new RectInt32(
            workArea.X + ((workArea.Width - width) / 2),
            workArea.Y + ((workArea.Height - height) / 2),
            width,
            height));
    }

    private double GetScale()
    {
        var dpi = NativeMethods.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
        return dpi == 0 ? 1.0 : dpi / 96.0;
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        var inactive = args.WindowActivationState == WindowActivationState.Deactivated;

        // Dim rather than swap brushes: Application.Current.Resources follows the Windows theme, not the theme chosen in
        // CombPilot, so a looked-up brush would draw white text on a light title bar when Windows is in dark mode.
        AppTitleText.Opacity = inactive ? 0.5 : 1.0;
        if (!inactive)
        {
            UpdateTitleBarColors();
        }
    }

    private void OnNavigationSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var tag = args.IsSettingsSelected ? SettingsTag : (args.SelectedItemContainer?.Tag as string) ?? SearchTag;
        var pageType = tag switch
        {
            SettingsTag => typeof(SettingsPage),
            AboutTag => typeof(AboutPage),
            _ => typeof(SearchPage),
        };

        if (ContentFrame.CurrentSourcePageType != pageType)
        {
            ContentFrame.Navigate(pageType, null, new EntranceNavigationTransitionInfo());
        }
    }

    private async void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_closeConfirmed || !_search.IsIndexing)
        {
            return;
        }

        args.Cancel = true;
        var dialogs = App.GetService<Presentation.Services.IDialogService>();
        if (await dialogs.ConfirmAsync("Close CombPilot?", "The index is still being updated. Documents read so far are kept, and the rest are read next time.", "Close", "Keep working"))
        {
            _search.CancelIndexingCommand.Execute(null);
            _closeConfirmed = true;

            // Give the indexer a moment to save what it has read before the process ends.
            for (var i = 0; i < 50 && _search.IsIndexing; i++)
            {
                await Task.Delay(100);
            }

            Close();
        }
    }

    private static partial class NativeMethods
    {
        [System.Runtime.InteropServices.LibraryImport("user32.dll")]
        [System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]
        public static partial uint GetDpiForWindow(nint hwnd);
    }
}
