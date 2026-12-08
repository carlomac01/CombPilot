// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using CombPilot.Presentation.Services;
using CombPilot.Presentation.ViewModels;
using Windows.System;

namespace CombPilot.App.Views;

public sealed partial class SearchPage : Page
{
    public SearchPage()
    {
        ViewModel = App.GetService<SearchViewModel>();
        InitializeComponent();
    }

    public SearchViewModel ViewModel { get; }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.InitializeAsync();
        if (ViewModel.CanSearch)
        {
            QueryBox.Focus(FocusState.Programmatic);
        }
    }

    private async void OnQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        // The two-way binding updates on text change; make sure the submitted text is what is searched.
        ViewModel.QueryText = args.QueryText;
        if (ViewModel.SearchCommand.CanExecute(null))
        {
            await ViewModel.SearchCommand.ExecuteAsync(null);
        }
    }

    private void OnFocusSearchInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = QueryBox.Focus(FocusState.Keyboard);
    }

    private async void OnUpdateIndexInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (ViewModel.UpdateIndexCommand.CanExecute(null))
        {
            await ViewModel.UpdateIndexCommand.ExecuteAsync(null);
        }
    }

    private void OnResultDoubleTapped(object sender, DoubleTappedRoutedEventArgs e) => ViewModel.OpenResultCommand.Execute(ViewModel.SelectedResult);

    private void OnResultsKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && ViewModel.SelectedResult is not null)
        {
            e.Handled = true;
            ViewModel.OpenResultCommand.Execute(ViewModel.SelectedResult);
        }
    }

    private static ResultItemViewModel? ItemOf(object sender) => (sender as FrameworkElement)?.Tag as ResultItemViewModel;

    private void OnOpenItemClick(object sender, RoutedEventArgs e) => ViewModel.OpenResultCommand.Execute(ItemOf(sender));

    private void OnRevealItemClick(object sender, RoutedEventArgs e) => ViewModel.RevealResultCommand.Execute(ItemOf(sender));

    private void OnCopyItemClick(object sender, RoutedEventArgs e) => ViewModel.CopyPathCommand.Execute(ItemOf(sender));

    private void OnOpenSelectedClick(object sender, RoutedEventArgs e) => ViewModel.OpenResultCommand.Execute(ViewModel.SelectedResult);

    private void OnRevealSelectedClick(object sender, RoutedEventArgs e) => ViewModel.RevealResultCommand.Execute(ViewModel.SelectedResult);

    private void OnCopySelectedClick(object sender, RoutedEventArgs e) => ViewModel.CopyPathCommand.Execute(ViewModel.SelectedResult);

    private void OnOpenFolderClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.FolderPath is { } folder)
        {
            App.GetService<IShellService>().OpenFolder(folder);
        }
    }
}
