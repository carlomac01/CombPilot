// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using CombPilot.Presentation.Services;

namespace CombPilot.App;

/// <summary>
/// Functions used from x:Bind expressions. Generated x:Bind code skips a function when its argument is null, so these
/// take non-nullable values only; view models expose nullable state through non-null properties.
/// </summary>
public static class Converters
{
    public static Visibility VisibleIfBoth(bool first, bool second) => first && second ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility VisibleIfText(string value) => string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;

    public static InfoBarSeverity SeverityOf(StatusSeverity severity) => severity switch
    {
        StatusSeverity.Success => InfoBarSeverity.Success,
        StatusSeverity.Warning => InfoBarSeverity.Warning,
        StatusSeverity.Error => InfoBarSeverity.Error,
        _ => InfoBarSeverity.Informational,
    };
}
