// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace CombPilot.Core.Extraction;

/// <summary>Reads text-based files: plain text, CSV, e-mail (.eml), RTF, HTML and XML.</summary>
internal static partial class PlainTextExtractor
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(5);

    public static string Extract(byte[] content, string extension, int maxCharacters)
    {
        var text = Decode(content);
        text = extension.ToUpperInvariant() switch
        {
            ".HTM" or ".HTML" or ".XML" => StripMarkup(text),
            ".RTF" => StripRtf(text),
            ".EML" => DecodeQuotedPrintableIfDeclared(text),
            _ => text,
        };

        return text.Length <= maxCharacters ? text : text[..maxCharacters];
    }

    /// <summary>Uses the byte-order mark when present, then strict UTF-8, then Latin-1 (close to Windows-1252).</summary>
    internal static string Decode(byte[] content)
    {
        var span = content.AsSpan();
        if (span.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            return Encoding.UTF8.GetString(span[3..]);
        }

        if (span.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            return Encoding.Unicode.GetString(span[2..]);
        }

        if (span.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            return Encoding.BigEndianUnicode.GetString(span[2..]);
        }

        try
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(span);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(span);
        }
    }

    internal static string StripMarkup(string markup)
    {
        try
        {
            var withoutCode = ScriptOrStyle().Replace(markup, " ");
            var withBreaks = BlockTag().Replace(withoutCode, "\n");
            var withoutTags = AnyTag().Replace(withBreaks, " ");
            return WebUtility.HtmlDecode(withoutTags);
        }
        catch (RegexMatchTimeoutException)
        {
            return markup;
        }
    }

    /// <summary>Removes RTF control words and groups, keeping the visible text (best effort).</summary>
    internal static string StripRtf(string rtf)
    {
        try
        {
            var text = RtfParagraph().Replace(rtf, "\n");
            text = RtfHexChar().Replace(text, m => ((char)Convert.ToByte(m.Groups[1].Value, 16)).ToString());
            text = RtfControlWord().Replace(text, string.Empty);
            return text.Replace("{", string.Empty, StringComparison.Ordinal).Replace("}", string.Empty, StringComparison.Ordinal);
        }
        catch (RegexMatchTimeoutException)
        {
            return rtf;
        }
    }

    /// <summary>Decodes quoted-printable e-mail bodies so phrases split by soft line breaks can be found.</summary>
    internal static string DecodeQuotedPrintableIfDeclared(string message)
    {
        if (!message.Contains("quoted-printable", StringComparison.OrdinalIgnoreCase))
        {
            return message;
        }

        try
        {
            var joined = SoftLineBreak().Replace(message, string.Empty);
            return QuotedByte().Replace(joined, m => ((char)Convert.ToByte(m.Groups[1].Value, 16)).ToString());
        }
        catch (RegexMatchTimeoutException)
        {
            return message;
        }
    }

    [GeneratedRegex(@"<(script|style)\b[^>]*>.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant, 5000)]
    private static partial Regex ScriptOrStyle();

    [GeneratedRegex(@"<\s*(br|/p|/div|/li|/tr|/h[1-6])\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 5000)]
    private static partial Regex BlockTag();

    [GeneratedRegex(@"<[^>]{0,4096}>", RegexOptions.CultureInvariant, 5000)]
    private static partial Regex AnyTag();

    [GeneratedRegex(@"\\par[d]?\b ?", RegexOptions.CultureInvariant, 5000)]
    private static partial Regex RtfParagraph();

    [GeneratedRegex(@"\\'([0-9a-fA-F]{2})", RegexOptions.CultureInvariant, 5000)]
    private static partial Regex RtfHexChar();

    [GeneratedRegex(@"\\[a-zA-Z]+-?\d* ?|\\[^a-zA-Z]", RegexOptions.CultureInvariant, 5000)]
    private static partial Regex RtfControlWord();

    [GeneratedRegex(@"=\r?\n", RegexOptions.CultureInvariant, 5000)]
    private static partial Regex SoftLineBreak();

    [GeneratedRegex(@"=([0-9A-F]{2})", RegexOptions.CultureInvariant, 5000)]
    private static partial Regex QuotedByte();

    internal static TimeSpan Timeout => RegexTimeout;
}

/// <summary>
/// Best-effort text recovery from legacy Word 97-2003 (.doc) files, which store text either as UTF-16 or as 8-bit
/// characters inside a compound file. Runs of readable characters are collected in both encodings.
/// </summary>
internal static class LegacyWordExtractor
{
    private const int MinimumRun = 4;

    public static string Extract(byte[] content, int maxCharacters)
    {
        var builder = new BoundedTextBuilder(maxCharacters);
        CollectUtf16(content, builder);
        CollectEightBit(content, builder);
        return builder.ToString();
    }

    private static bool IsReadable(char c) =>
        char.IsLetterOrDigit(c) || char.IsPunctuation(c) || char.IsSymbol(c) || c is ' ' or '\t' or '\r' or '\n' or '\u00A0';

    private static void CollectUtf16(byte[] content, BoundedTextBuilder builder)
    {
        var run = new StringBuilder();
        for (var i = 0; i + 1 < content.Length && !builder.IsFull; i += 2)
        {
            var c = (char)(content[i] | (content[i + 1] << 8));
            if (IsReadable(c) && c < 0x2FFF)
            {
                run.Append(c == '\r' ? '\n' : c);
                continue;
            }

            Flush(run, builder);
        }

        Flush(run, builder);
    }

    private static void CollectEightBit(byte[] content, BoundedTextBuilder builder)
    {
        var run = new StringBuilder();
        foreach (var b in content)
        {
            if (builder.IsFull)
            {
                break;
            }

            var c = (char)b;
            if (b is >= 0x20 and < 0x7F || b is 0x09 or 0x0D || b >= 0xA0)
            {
                run.Append(c == '\r' ? '\n' : c);
                continue;
            }

            Flush(run, builder);
        }

        Flush(run, builder);
    }

    private static void Flush(StringBuilder run, BoundedTextBuilder builder)
    {
        // Short fragments are almost always binary noise; real text has at least one letter and some length.
        if (run.Length >= MinimumRun && run.ToString().Count(char.IsLetter) >= MinimumRun - 1)
        {
            builder.Append(run.ToString());
            builder.EndLine();
        }

        run.Clear();
    }
}
