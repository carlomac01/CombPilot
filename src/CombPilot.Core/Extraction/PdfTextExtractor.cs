// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace CombPilot.Core.Extraction;

/// <summary>Reads the text layer of PDF files with PdfPig.</summary>
internal static class PdfTextExtractor
{
    /// <summary>Fewer letters and digits than this per page means the PDF is probably a scan.</summary>
    public const int ScannedPageThreshold = 25;

    public static PdfText Extract(Stream stream, int maxCharacters, CancellationToken cancellationToken)
    {
        try
        {
            using var document = PdfDocument.Open(stream, new ParsingOptions
            {
                UseLenientParsing = true,
                SkipMissingFonts = true,
                ClipPaths = false,
            });

            var builder = new BoundedTextBuilder(maxCharacters);
            var pages = 0;
            foreach (var page in document.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                pages++;
                builder.Append(ContentOrderTextExtractor.GetText(page));
                builder.EndLine();
                if (builder.IsFull)
                {
                    break;
                }
            }

            return new PdfText(builder.ToString(), pages);
        }
        catch (Exception ex) when (IsPdfPigException(ex))
        {
            var encrypted = ex.GetType().Name.Contains("Encrypted", StringComparison.Ordinal);
            throw new DocumentReadException(encrypted ? "The PDF is password-protected." : "The PDF is damaged or not a valid PDF.", ex)
            {
                Error = encrypted ? ExtractionError.PasswordProtected : ExtractionError.Damaged,
            };
        }
    }

    /// <summary>True when the text layer is too sparse to be the real content (a scanned document).</summary>
    public static bool LooksScanned(PdfText text)
    {
        var meaningful = text.Text.Count(char.IsLetterOrDigit);
        return meaningful < ScannedPageThreshold * Math.Max(1, text.Pages);
    }

    // PdfPig throws its own exception types (and occasionally framework ones) for malformed files.
    private static bool IsPdfPigException(Exception ex) =>
        ex.GetType().Namespace?.StartsWith("UglyToad.PdfPig", StringComparison.Ordinal) == true
        || ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException or FormatException or NotSupportedException or InvalidCastException;
}

internal sealed record PdfText(string Text, int Pages);
