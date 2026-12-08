// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using CombPilot.Core.Documents;
using CombPilot.Core.Indexing;

namespace CombPilot.Core.Search;

/// <summary>Searches the extracted text of an index.</summary>
public interface ISearchEngine
{
    SearchResults Search(DocumentIndex index, string query, SearchOptions options, CancellationToken cancellationToken);
}

public sealed class SearchEngine : ISearchEngine
{
    /// <summary>Stop counting matches in one document beyond this (the count is shown as "1000+").</summary>
    public const int MaxCountedMatches = 1000;

    public SearchResults Search(DocumentIndex index, string query, SearchOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(options);
        var stopwatch = Stopwatch.StartNew();

        var terms = QueryParser.ParseTerms(query, options.Mode);
        var patterns = terms.Select(t => QueryParser.BuildPattern(t, options.MatchCase, options.WholeWords)).ToArray();
        var kinds = options.Group == DocumentGroup.All ? null : DocumentTypes.KindsInGroup(options.Group).ToHashSet();
        var candidates = index.Entries.Where(e => kinds is null || kinds.Contains(e.Kind)).ToList();

        var hits = new ConcurrentBag<SearchHit>();
        try
        {
            Parallel.ForEach(candidates, new ParallelOptions { CancellationToken = cancellationToken }, entry =>
            {
                var hit = Match(index, entry, patterns, options);
                if (hit is not null)
                {
                    hits.Add(hit);
                }
            });
        }
        catch (AggregateException ex) when (ex.InnerException is RegexMatchTimeoutException)
        {
            throw new InvalidQueryException("The search took too long. Try a more specific phrase.", ex.InnerException);
        }

        var ordered = hits
            .OrderByDescending(h => h.MatchCount)
            .ThenByDescending(h => h.MatchedFileName)
            .ThenBy(h => h.Entry.RelativePath, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        stopwatch.Stop();
        return new SearchResults(ordered, candidates.Count, candidates.Count(e => !e.HasText), stopwatch.Elapsed);
    }

    private static SearchHit? Match(DocumentIndex index, IndexEntry entry, Regex[] patterns, SearchOptions options)
    {
        var text = entry.Text;
        var spans = new List<TextSpan>();
        var termFound = new bool[patterns.Length];
        var nameMatched = false;
        var fileName = entry.FileName;

        for (var t = 0; t < patterns.Length; t++)
        {
            if (options.IncludeFileNames && patterns[t].IsMatch(fileName))
            {
                termFound[t] = true;
                nameMatched = true;
            }

            if (text.Length == 0)
            {
                continue;
            }

            for (var match = patterns[t].Match(text); match.Success && spans.Count < MaxCountedMatches; match = match.NextMatch())
            {
                termFound[t] = true;
                if (match.Length > 0)
                {
                    spans.Add(new TextSpan(match.Index, match.Length));
                }
            }
        }

        var isMatch = options.Mode == SearchMode.AnyWord ? termFound.Any(f => f) : termFound.All(f => f);
        if (!isMatch)
        {
            return null;
        }

        spans.Sort((a, b) => a.Start.CompareTo(b.Start));
        var snippets = SnippetBuilder.Build(text, spans, options.SnippetContext, options.MaxSnippetsPerDocument);
        return new SearchHit(entry, index.FullPathOf(entry), spans.Count, snippets, nameMatched);
    }
}

/// <summary>Builds short, single-line extracts around matches, merging matches that are close together.</summary>
public static class SnippetBuilder
{
    public static IReadOnlyList<Snippet> Build(string text, IReadOnlyList<TextSpan> matches, int context, int maxSnippets)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(matches);
        var snippets = new List<Snippet>();
        var i = 0;
        while (i < matches.Count && snippets.Count < maxSnippets)
        {
            var start = Math.Max(0, matches[i].Start - context);
            var end = Math.Min(text.Length, matches[i].End + context);
            var group = new List<TextSpan> { matches[i] };
            i++;

            // Merge following matches whose context overlaps this window.
            while (i < matches.Count && matches[i].Start - context <= end)
            {
                if (matches[i].Start >= group[^1].End)
                {
                    group.Add(matches[i]);
                }

                end = Math.Min(text.Length, Math.Max(end, matches[i].End + context));
                i++;
            }

            snippets.Add(Render(text, start, end, group));
        }

        return snippets;
    }

    private static Snippet Render(string text, int start, int end, List<TextSpan> group)
    {
        // Snap the window to word boundaries so snippets do not start or end mid-word.
        var firstMatch = group[0].Start;
        var lastMatchEnd = group[^1].End;
        if (start > 0)
        {
            var space = text.IndexOfAny([' ', '\n', '\t', '\r'], start, firstMatch - start);
            start = space >= 0 ? space + 1 : start;
        }

        if (end < text.Length)
        {
            var space = end > lastMatchEnd ? text.LastIndexOfAny([' ', '\n', '\t', '\r'], end - 1, end - lastMatchEnd) : -1;
            end = space >= 0 ? space : end;
        }

        // Collapse whitespace (including line breaks) to single spaces, remembering where each source character went.
        var builder = new StringBuilder(end - start + 2);
        var map = new int[end - start + 1];
        if (start > 0)
        {
            builder.Append('…');
        }

        var previousWasSpace = false;
        for (var p = start; p < end; p++)
        {
            map[p - start] = builder.Length;
            var c = text[p];
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                if (!previousWasSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                }

                previousWasSpace = true;
            }
            else
            {
                builder.Append(c);
                previousWasSpace = false;
            }
        }

        map[end - start] = builder.Length;
        var trimmedLength = builder.ToString().TrimEnd().Length;
        builder.Length = trimmedLength;
        if (end < text.Length)
        {
            builder.Append('…');
        }

        var highlights = group
            .Select(m => new TextSpan(map[m.Start - start], Math.Max(1, Math.Min(map[m.End - start], trimmedLength) - map[m.Start - start])))
            .ToList();
        return new Snippet(builder.ToString(), highlights);
    }
}
