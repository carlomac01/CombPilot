// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Globalization;
using CombPilot.Core.Documents;
using CombPilot.Core.Extraction;
using CombPilot.Core.Search;

namespace CombPilot.Presentation.ViewModels;

/// <summary>One document in the results list.</summary>
public sealed class ResultItemViewModel
{
    public ResultItemViewModel(SearchHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        Hit = hit;
        FileName = hit.Entry.FileName;
        var folder = Path.GetDirectoryName(hit.Entry.RelativePath);
        Location = string.IsNullOrEmpty(folder) ? string.Empty : folder;
        FullPath = hit.FullPath;
        TypeText = DocumentTypes.DisplayName(hit.Entry.Kind);
        Glyph = GlyphFor(hit.Entry.Kind);
        IsOcr = hit.Entry.Method == ExtractionMethod.Ocr;
        ModifiedText = hit.Entry.LastWriteUtc.ToLocalTime().ToString("d MMM yyyy", CultureInfo.CurrentCulture);
        MatchText = hit.MatchCount switch
        {
            0 when hit.MatchedFileName => "Name matches",
            >= SearchEngine.MaxCountedMatches => $"{SearchEngine.MaxCountedMatches}+ matches",
            1 => "1 match",
            _ => $"{hit.MatchCount} matches",
        };
        Snippets = hit.Snippets.Select(s => new SnippetViewModel(s.Text, s.Highlights)).ToList();
        Preview = Snippets.Count > 0 ? Snippets[0] : new SnippetViewModel("The file name matches your search.", []);
        Details = string.Join(" · ", new[] { TypeText, ModifiedText, IsOcr ? "Read by OCR" : null, Location.Length > 0 ? Location : null }.Where(s => s is not null));
        AutomationName = $"{FileName}, {MatchText}, {TypeText}";
    }

    public SearchHit Hit { get; }

    public string FileName { get; }

    /// <summary>Sub-folder within the searched folder (empty for the top level).</summary>
    public string Location { get; }

    public string FullPath { get; }

    public string TypeText { get; }

    /// <summary>Segoe Fluent Icons glyph for the document type.</summary>
    public string Glyph { get; }

    public bool IsOcr { get; }

    public string ModifiedText { get; }

    public string MatchText { get; }

    public string Details { get; }

    public IReadOnlyList<SnippetViewModel> Snippets { get; }

    public SnippetViewModel Preview { get; }

    public string AutomationName { get; }

    /// <summary>Screen readers name list items from ToString(), so it returns the accessible description.</summary>
    public override string ToString() => AutomationName;

    public string MoreMatchesText =>
        Hit.MatchCount > Snippets.Sum(s => s.Highlights.Count) && Snippets.Count > 0
            ? $"Showing the first {Snippets.Count} extracts. Open the document to see every match."
            : string.Empty;

    private static string GlyphFor(DocumentKind kind) => kind switch
    {
        DocumentKind.Pdf => "",
        DocumentKind.Word or DocumentKind.LegacyWord => "",
        DocumentKind.Excel => "",
        DocumentKind.PowerPoint => "",
        DocumentKind.Image => "",
        DocumentKind.Web => "",
        _ => "",
    };
}

/// <summary>An extract with highlighted ranges.</summary>
public sealed record SnippetViewModel(string Text, IReadOnlyList<TextSpan> Highlights);
