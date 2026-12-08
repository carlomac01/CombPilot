// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using CombPilot.Core.Documents;
using CombPilot.Core.Indexing;

namespace CombPilot.Core.Search;

public enum SearchMode
{
    /// <summary>The words in this order (line breaks and extra spaces between them are ignored).</summary>
    Phrase,

    /// <summary>Every word (or "quoted phrase") somewhere in the document.</summary>
    AllWords,

    /// <summary>At least one of the words (or "quoted phrases").</summary>
    AnyWord,
}

public sealed record SearchOptions
{
    public SearchMode Mode { get; init; } = SearchMode.Phrase;

    public bool MatchCase { get; init; }

    public bool WholeWords { get; init; }

    public bool IncludeFileNames { get; init; } = true;

    public DocumentGroup Group { get; init; } = DocumentGroup.All;

    public int MaxSnippetsPerDocument { get; init; } = 25;

    /// <summary>Characters of context shown either side of a match.</summary>
    public int SnippetContext { get; init; } = 90;
}

/// <summary>A highlighted range within a snippet.</summary>
public readonly record struct TextSpan(int Start, int Length)
{
    public int End => Start + Length;
}

/// <summary>A short extract around one or more matches.</summary>
public sealed record Snippet(string Text, IReadOnlyList<TextSpan> Highlights);

/// <summary>One matching document.</summary>
public sealed record SearchHit(IndexEntry Entry, string FullPath, int MatchCount, IReadOnlyList<Snippet> Snippets, bool MatchedFileName);

public sealed record SearchResults(IReadOnlyList<SearchHit> Hits, int DocumentsSearched, int DocumentsWithoutText, TimeSpan Elapsed)
{
    public static SearchResults Empty { get; } = new([], 0, 0, TimeSpan.Zero);

    public int TotalMatches => Hits.Sum(h => h.MatchCount);
}

/// <summary>Thrown for a query that cannot be searched; the message is shown to the user.</summary>
public sealed class InvalidQueryException : Exception
{
    public InvalidQueryException()
    {
    }

    public InvalidQueryException(string message)
        : base(message)
    {
    }

    public InvalidQueryException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
