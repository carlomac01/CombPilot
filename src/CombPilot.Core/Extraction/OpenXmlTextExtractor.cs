// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;

namespace CombPilot.Core.Extraction;

/// <summary>
/// Reads the text of Office Open XML documents (Word, Excel, PowerPoint) directly from their ZIP parts.
/// External entities and DTDs are prohibited, and every part is size-limited while it is decompressed.
/// </summary>
internal static partial class OpenXmlTextExtractor
{
    private const long MaxPartBytes = 64L * 1024 * 1024;
    private const int MaxEntries = 10_000;

    private static readonly XmlReaderSettings ReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
        IgnoreWhitespace = false,
        MaxCharactersFromEntities = 1024,
        CloseInput = true,
    };

    public static string ExtractWord(Stream stream, int maxCharacters, CancellationToken cancellationToken)
    {
        using var archive = Open(stream);
        var builder = new BoundedTextBuilder(maxCharacters);

        // Body first, then headers, footers, notes and comments.
        var parts = archive.Entries
            .Where(e => e.FullName.Equals("word/document.xml", StringComparison.OrdinalIgnoreCase)
                        || e.FullName.Equals("word/document2.xml", StringComparison.OrdinalIgnoreCase))
            .Concat(archive.Entries.Where(e => WordSecondaryPart().IsMatch(e.FullName)).OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase));
        foreach (var part in parts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReadPart(part, builder, paragraphElements: ["p"], cellElements: []);
        }

        return builder.ToString();
    }

    /// <summary>
    /// The pictures embedded in a Word document (for example a pasted scan of a letter), for OCR when the document has
    /// no text of its own. At most <paramref name="maxImages"/> images of up to 32 MB each are returned.
    /// </summary>
    public static IReadOnlyList<byte[]> ReadWordImages(Stream stream, int maxImages, CancellationToken cancellationToken)
    {
        using var archive = Open(stream);
        var images = new List<byte[]>();
        foreach (var entry in archive.Entries.Where(e => WordMediaImage().IsMatch(e.FullName)).OrderBy(e => PartNumber(e.FullName)).Take(maxImages))
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var input = new LimitedReadStream(entry.Open(), 32L * 1024 * 1024);
            using var buffer = new MemoryStream();
            input.CopyTo(buffer);
            images.Add(buffer.ToArray());
        }

        return images;
    }

    public static string ExtractExcel(Stream stream, int maxCharacters, CancellationToken cancellationToken)
    {
        using var archive = Open(stream);
        var builder = new BoundedTextBuilder(maxCharacters);

        // Shared strings hold almost all cell text; inline strings live in the worksheets themselves.
        var shared = archive.Entries.FirstOrDefault(e => e.FullName.Equals("xl/sharedStrings.xml", StringComparison.OrdinalIgnoreCase));
        if (shared is not null)
        {
            ReadPart(shared, builder, paragraphElements: ["si"], cellElements: []);
        }

        foreach (var sheet in archive.Entries.Where(e => ExcelSheetPart().IsMatch(e.FullName)).OrderBy(e => PartNumber(e.FullName)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReadPart(sheet, builder, paragraphElements: ["row"], cellElements: ["is"]);
        }

        return builder.ToString();
    }

    public static string ExtractPowerPoint(Stream stream, int maxCharacters, CancellationToken cancellationToken)
    {
        using var archive = Open(stream);
        var builder = new BoundedTextBuilder(maxCharacters);

        var slides = archive.Entries.Where(e => SlidePart().IsMatch(e.FullName)).OrderBy(e => PartNumber(e.FullName));
        var notes = archive.Entries.Where(e => NotesPart().IsMatch(e.FullName)).OrderBy(e => PartNumber(e.FullName));
        foreach (var part in slides.Concat(notes))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReadPart(part, builder, paragraphElements: ["p"], cellElements: []);
        }

        return builder.ToString();
    }

    private static ZipArchive Open(Stream stream)
    {
        var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        if (archive.Entries.Count > MaxEntries)
        {
            archive.Dispose();
            throw new DocumentReadException("The document contains too many parts.") { Error = ExtractionError.TooLarge };
        }

        return archive;
    }

    /// <summary>
    /// Appends the text of one XML part. Text lives in &lt;t&gt; elements (w:t, a:t and the spreadsheet t); tabs and
    /// breaks become whitespace, and the end of each paragraph-like element becomes a line break.
    /// </summary>
    private static void ReadPart(ZipArchiveEntry entry, BoundedTextBuilder builder, string[] paragraphElements, string[] cellElements)
    {
        using var stream = new LimitedReadStream(entry.Open(), MaxPartBytes);
        using var reader = XmlReader.Create(stream, ReaderSettings);
        var inText = false;
        while (reader.Read() && !builder.IsFull)
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                    var name = reader.LocalName;
                    if (name == "t" && !reader.IsEmptyElement)
                    {
                        inText = true;
                    }
                    else if (name is "tab")
                    {
                        builder.Append('\t');
                    }
                    else if (name is "br" or "cr")
                    {
                        builder.Append('\n');
                    }

                    break;

                case XmlNodeType.Text:
                case XmlNodeType.SignificantWhitespace:
                case XmlNodeType.Whitespace:
                case XmlNodeType.CDATA:
                    if (inText)
                    {
                        builder.Append(reader.Value);
                    }

                    break;

                case XmlNodeType.EndElement:
                    if (reader.LocalName == "t")
                    {
                        inText = false;
                    }
                    else if (Array.IndexOf(paragraphElements, reader.LocalName) >= 0)
                    {
                        builder.EndLine();
                    }
                    else if (Array.IndexOf(cellElements, reader.LocalName) >= 0)
                    {
                        builder.Append('\t');
                    }

                    break;
            }
        }

        builder.EndLine();
    }

    private static int PartNumber(string name)
    {
        var match = TrailingNumber().Match(name);
        return match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : int.MaxValue;
    }

    [GeneratedRegex(@"^word/(header|footer)\d*\.xml$|^word/(footnotes|endnotes|comments)\.xml$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WordSecondaryPart();

    [GeneratedRegex(@"^word/media/[^/]+\.(png|jpe?g|bmp|gif|tiff?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WordMediaImage();

    [GeneratedRegex(@"^xl/worksheets/sheet\d+\.xml$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExcelSheetPart();

    [GeneratedRegex(@"^ppt/slides/slide\d+\.xml$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SlidePart();

    [GeneratedRegex(@"^ppt/notesSlides/notesSlide\d+\.xml$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotesPart();

    [GeneratedRegex(@"(\d+)\.xml$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingNumber();
}
