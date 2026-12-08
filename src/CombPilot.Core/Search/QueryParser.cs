// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Text;
using System.Text.RegularExpressions;

namespace CombPilot.Core.Search;

/// <summary>Turns what the user typed into search terms and safe regular expressions.</summary>
public static class QueryParser
{
    public const int MaxQueryLength = 500;
    public const int MaxTerms = 32;
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Splits the query into terms. In phrase mode the whole query is one term. Otherwise each word is a term, and
    /// text in "double quotes" is kept together as a phrase.
    /// </summary>
    public static IReadOnlyList<string> ParseTerms(string query, SearchMode mode)
    {
        ArgumentNullException.ThrowIfNull(query);
        var trimmed = query.Trim();
        if (trimmed.Length == 0)
        {
            throw new InvalidQueryException("Type a word or phrase to search for.");
        }

        if (trimmed.Length > MaxQueryLength)
        {
            throw new InvalidQueryException($"The search is too long. Use at most {MaxQueryLength} characters.");
        }

        if (mode == SearchMode.Phrase)
        {
            var phrase = trimmed.Trim('"', '“', '”').Trim();
            return phrase.Length == 0 ? throw new InvalidQueryException("Type a word or phrase to search for.") : [phrase];
        }

        var terms = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        foreach (var c in trimmed)
        {
            if (c is '"' or '“' or '”')
            {
                Add(terms, current);
                inQuotes = !inQuotes;
            }
            else if (char.IsWhiteSpace(c) && !inQuotes)
            {
                Add(terms, current);
            }
            else
            {
                current.Append(c);
            }
        }

        Add(terms, current);
        var distinct = terms.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (distinct.Count == 0)
        {
            throw new InvalidQueryException("Type a word or phrase to search for.");
        }

        return distinct.Count > MaxTerms
            ? throw new InvalidQueryException($"Use at most {MaxTerms} words.")
            : distinct;

        static void Add(List<string> terms, StringBuilder current)
        {
            var term = current.ToString().Trim();
            if (term.Length > 0)
            {
                terms.Add(term);
            }

            current.Clear();
        }
    }

    /// <summary>
    /// Builds a regular expression for one term. The user's text is always escaped (it is never interpreted as a
    /// pattern). Any run of whitespace in the term matches any run of whitespace in the document, so phrases split
    /// across lines or pages are still found; typographic quotes, apostrophes and dashes match their plain forms.
    /// </summary>
    public static Regex BuildPattern(string term, bool matchCase, bool wholeWords)
    {
        ArgumentNullException.ThrowIfNull(term);
        var words = term.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var pattern = new StringBuilder();
        for (var i = 0; i < words.Length; i++)
        {
            if (i > 0)
            {
                pattern.Append(@"\s+");
            }

            foreach (var c in words[i])
            {
                pattern.Append(c switch
                {
                    '\'' or '‘' or '’' => "['‘’]",
                    '"' or '“' or '”' => "[\"“”]",
                    '-' or '‐' or '‑' or '–' or '—' => "[-‐‑–—]",
                    _ => Regex.Escape(c.ToString()),
                });
            }
        }

        var body = pattern.ToString();
        if (wholeWords)
        {
            body = $@"(?<![\p{{L}}\p{{N}}_]){body}(?![\p{{L}}\p{{N}}_])";
        }

        var options = RegexOptions.CultureInvariant | RegexOptions.Compiled;
        if (!matchCase)
        {
            options |= RegexOptions.IgnoreCase;
        }

        return new Regex(body, options, MatchTimeout);
    }
}
