// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using CombPilot.Presentation.ViewModels;
using Windows.UI.ViewManagement;

namespace CombPilot.App.Controls;

/// <summary>
/// Attached property that shows a search extract in a TextBlock with the matched words emphasised: they are
/// semibold and highlighted, so the match is visible without relying on colour alone.
/// </summary>
public static class SnippetText
{
    public static readonly DependencyProperty SnippetProperty = DependencyProperty.RegisterAttached(
        "Snippet",
        typeof(SnippetViewModel),
        typeof(SnippetText),
        new PropertyMetadata(null, OnSnippetChanged));

    public static SnippetViewModel? GetSnippet(TextBlock element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (SnippetViewModel?)element.GetValue(SnippetProperty);
    }

    public static void SetSnippet(TextBlock element, SnippetViewModel? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(SnippetProperty, value);
    }

    private static void OnSnippetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock block)
        {
            return;
        }

        block.Inlines.Clear();
        block.TextHighlighters.Clear();
        if (e.NewValue is not SnippetViewModel snippet)
        {
            return;
        }

        var text = snippet.Text;
        var position = 0;
        var highlighter = CreateHighlighter();
        foreach (var span in snippet.Highlights.OrderBy(h => h.Start))
        {
            var start = Math.Clamp(span.Start, position, text.Length);
            var end = Math.Clamp(span.End, start, text.Length);
            if (end <= start)
            {
                continue;
            }

            if (start > position)
            {
                block.Inlines.Add(new Run { Text = text[position..start] });
            }

            block.Inlines.Add(new Run { Text = text[start..end], FontWeight = FontWeights.SemiBold });
            highlighter.Ranges.Add(new TextRange(start, end - start));
            position = end;
        }

        if (position < text.Length)
        {
            block.Inlines.Add(new Run { Text = text[position..] });
        }

        block.TextHighlighters.Add(highlighter);
    }

    private static TextHighlighter CreateHighlighter()
    {
        // In high-contrast themes the system highlight colours are used (the default when no brushes are set).
        if (new AccessibilitySettings().HighContrast)
        {
            return new TextHighlighter();
        }

        // Elsewhere, a translucent accent works on light and dark backgrounds without changing the text colour.
        var accent = (Windows.UI.Color)Application.Current.Resources["SystemAccentColor"];
        return new TextHighlighter
        {
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0x55, accent.R, accent.G, accent.B)),
        };
    }
}
