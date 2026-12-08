// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using CombPilot.Core.Documents;
using CombPilot.Core.Extraction;
using CombPilot.Core.Search;

namespace CombPilot.Tests.Core;

public sealed class QueryParserTests
{
    [Fact]
    public void Phrase_IsOneTerm_AndOuterQuotesAreRemoved()
    {
        Assert.Equal(["Phase 2 Review"], QueryParser.ParseTerms("  \"Phase 2 Review\" ", SearchMode.Phrase));
    }

    [Fact]
    public void AllWords_SplitsWords_AndKeepsQuotedPhrases()
    {
        Assert.Equal(["\u0070lan", "Phase 2", "approval"], QueryParser.ParseTerms("plan \"Phase 2\" approval plan", SearchMode.AllWords));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\"\"")]
    public void EmptyQuery_IsRejected(string query)
    {
        Assert.Throws<InvalidQueryException>(() => QueryParser.ParseTerms(query, SearchMode.Phrase));
    }

    [Fact]
    public void OverlongQuery_IsRejected()
    {
        Assert.Throws<InvalidQueryException>(() => QueryParser.ParseTerms(new string('a', QueryParser.MaxQueryLength + 1), SearchMode.Phrase));
    }

    [Theory]
    [InlineData("Phase 2 Review", "the Phase 2\r\n  Review will", true)]
    [InlineData("Phase 2 Review", "the Phase\u00A02 Review", true)]
    [InlineData("phase 2 review", "Phase 2 Review", true)]
    [InlineData("Phase 2 Review", "Phase 22 Review", false)]
    [InlineData("parent's", "parent\u2019s evening", true)]
    [InlineData("drop-off", "drop\u2013off times", true)]
    public void Pattern_ToleratesWhitespaceAndTypography(string term, string text, bool expected)
    {
        Assert.Equal(expected, QueryParser.BuildPattern(term, matchCase: false, wholeWords: false).IsMatch(text));
    }

    [Fact]
    public void Pattern_TreatsUserTextLiterally()
    {
        var pattern = QueryParser.BuildPattern("(a+)+$ [x] .*", matchCase: false, wholeWords: false);
        Assert.Matches(pattern, "value (a+)+$ [x] .* here");
        Assert.DoesNotMatch(pattern, "aaaa x anything");
    }

    [Fact]
    public void WholeWords_DoNotMatchInsideWords()
    {
        var pattern = QueryParser.BuildPattern("plan", matchCase: false, wholeWords: true);
        Assert.Matches(pattern, "Phase 2 plan.");
        Assert.DoesNotMatch(pattern, "planet tour");
    }

    [Fact]
    public void MatchCase_IsRespected()
    {
        Assert.DoesNotMatch(QueryParser.BuildPattern("Phase", matchCase: true, wholeWords: false), "phase");
        Assert.Matches(QueryParser.BuildPattern("Phase", matchCase: false, wholeWords: false), "phase");
    }
}

public sealed class SearchEngineTests
{
    private static readonly string Folder = @"C:\Letters";
    private readonly SearchEngine _engine = new();

    private static readonly IndexEntrySet Set = new();

    private sealed class IndexEntrySet
    {
        public CombPilot.Core.Indexing.DocumentIndex Index { get; } = Documents.Index(
            Folder,
            Documents.Entry("email_1.pdf", "Hello everyone on the Phase 2 team,\nWe are pleased to confirm that the Phase 2\nReview will be held next Wednesday."),
            Documents.Entry("email_2.pdf", "Phase 1 plan approval form. Please return by Friday."),
            Documents.Entry(@"Sub\Plan notes.docx", "Attach the plan."),
            Documents.Entry("scan.png", "PHASE 2 REVIEW meeting agenda", ExtractionMethod.Ocr),
            Documents.Entry("empty.pdf", string.Empty, ExtractionMethod.NoText));
    }

    [Fact]
    public void Phrase_FindsMatchesAcrossLineBreaks_AndCountsThem()
    {
        var results = _engine.Search(Set.Index, "Phase 2 Review", new SearchOptions(), CancellationToken.None);

        Assert.Equal(2, results.Hits.Count);
        Assert.Equal(["email_1.pdf", "scan.png"], results.Hits.Select(h => h.Entry.RelativePath).Order());
        Assert.Equal(5, results.DocumentsSearched);
        Assert.Equal(1, results.DocumentsWithoutText);
        Assert.Equal(@"C:\Letters\email_1.pdf", results.Hits.Single(h => h.Entry.RelativePath == "email_1.pdf").FullPath);
    }

    [Fact]
    public void Snippet_HighlightsExactlyTheMatchedText()
    {
        var hit = _engine.Search(Set.Index, "Phase 2 Review", new SearchOptions(), CancellationToken.None)
            .Hits.Single(h => h.Entry.RelativePath == "email_1.pdf");

        var snippet = Assert.Single(hit.Snippets);
        var highlight = Assert.Single(snippet.Highlights);
        Assert.Equal("Phase 2 Review", snippet.Text.Substring(highlight.Start, highlight.Length));
        Assert.DoesNotContain('\n', snippet.Text);
    }

    [Fact]
    public void MatchCase_ExcludesDifferentCase()
    {
        var results = _engine.Search(Set.Index, "Phase 2 Review", new SearchOptions { MatchCase = true }, CancellationToken.None);
        Assert.Equal("email_1.pdf", Assert.Single(results.Hits).Entry.RelativePath);
    }

    [Fact]
    public void AllWords_RequiresEveryWord_AnyWord_RequiresOne()
    {
        var all = _engine.Search(Set.Index, "plan approval", new SearchOptions { Mode = SearchMode.AllWords }, CancellationToken.None);
        var any = _engine.Search(Set.Index, "plan approval", new SearchOptions { Mode = SearchMode.AnyWord }, CancellationToken.None);

        Assert.Equal(["email_2.pdf"], all.Hits.Select(h => h.Entry.RelativePath));
        Assert.Equal(2, any.Hits.Count);
    }

    [Fact]
    public void FileNames_AreSearched_UnlessTurnedOff()
    {
        var withNames = _engine.Search(Set.Index, "notes", new SearchOptions(), CancellationToken.None);
        var withoutNames = _engine.Search(Set.Index, "notes", new SearchOptions { IncludeFileNames = false }, CancellationToken.None);

        var hit = Assert.Single(withNames.Hits);
        Assert.True(hit.MatchedFileName);
        Assert.Equal(0, hit.MatchCount);
        Assert.Empty(withoutNames.Hits);
    }

    [Fact]
    public void TypeFilter_LimitsDocuments()
    {
        var results = _engine.Search(Set.Index, "Phase 2 Review", new SearchOptions { Group = DocumentGroup.Images }, CancellationToken.None);
        Assert.Equal("scan.png", Assert.Single(results.Hits).Entry.RelativePath);
        Assert.Equal(1, results.DocumentsSearched);
    }

    [Fact]
    public void Results_AreOrderedByMatchCount()
    {
        var index = Documents.Index(Folder, Documents.Entry("one.txt", "plan"), Documents.Entry("three.txt", "plan plan plan"));
        var results = _engine.Search(index, "plan", new SearchOptions(), CancellationToken.None);
        Assert.Equal(["three.txt", "one.txt"], results.Hits.Select(h => h.Entry.RelativePath));
        Assert.Equal(4, results.TotalMatches);
    }
}

public sealed class SnippetBuilderTests
{
    [Fact]
    public void NearbyMatches_AreMergedIntoOneSnippet()
    {
        var text = "alpha plan beta plan gamma";
        var spans = new List<TextSpan> { new(6, 4), new(16, 4) };
        var snippet = Assert.Single(SnippetBuilder.Build(text, spans, context: 20, maxSnippets: 10));
        Assert.Equal(2, snippet.Highlights.Count);
        Assert.All(snippet.Highlights, h => Assert.Equal("plan", snippet.Text.Substring(h.Start, h.Length)));
    }

    [Fact]
    public void DistantMatches_GetSeparateSnippets_WithEllipses()
    {
        var text = "plan " + new string('x', 50) + " " + string.Join(' ', Enumerable.Repeat("word", 100)) + " plan end";
        var spans = new List<TextSpan> { new(0, 4), new(text.LastIndexOf("plan", StringComparison.Ordinal), 4) };
        var snippets = SnippetBuilder.Build(text, spans, context: 30, maxSnippets: 10);

        Assert.Equal(2, snippets.Count);
        Assert.EndsWith("…", snippets[0].Text, StringComparison.Ordinal);
        Assert.StartsWith("…", snippets[1].Text, StringComparison.Ordinal);
        Assert.All(snippets, s => Assert.Equal("plan", s.Text.Substring(s.Highlights[0].Start, s.Highlights[0].Length)));
    }

    [Fact]
    public void SnippetCount_IsLimited()
    {
        var text = string.Join(new string(' ', 400), Enumerable.Repeat("plan", 50));
        var spans = Enumerable.Range(0, 50).Select(i => new TextSpan(i * 404, 4)).ToList();
        Assert.Equal(5, SnippetBuilder.Build(text, spans, context: 20, maxSnippets: 5).Count);
    }
}

public sealed class CsvExporterTests
{
    [Theory]
    [InlineData("=HYPERLINK(\"x\")", "\"'=HYPERLINK(\"\"x\"\")\"")]
    [InlineData("+1", "\"'+1\"")]
    [InlineData("-cmd", "\"'-cmd\"")]
    [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
    [InlineData("plain, text", "\"plain, text\"")]
    public void Cells_AreQuotedAndFormulasNeutralised(string value, string expected)
    {
        Assert.Equal(expected, CsvExporter.Escape(value));
    }

    [Fact]
    public void Export_WritesHeaderAndOneRowPerHit()
    {
        var index = Documents.Index(@"C:\Letters", Documents.Entry("a.pdf", "Phase 2 Review"));
        var results = new SearchEngine().Search(index, "Phase 2 Review", new SearchOptions(), CancellationToken.None);
        using var writer = new StringWriter();

        CsvExporter.Write(writer, "Phase 2 Review", results.Hits);

        var lines = writer.ToString().Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);
        Assert.StartsWith("\"File name\"", lines[1], StringComparison.Ordinal);
        Assert.StartsWith("\"a.pdf\"", lines[2], StringComparison.Ordinal);
    }
}
