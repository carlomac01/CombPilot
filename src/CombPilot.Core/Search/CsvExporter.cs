// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Globalization;
using CombPilot.Core.Documents;
using CombPilot.Core.Extraction;

namespace CombPilot.Core.Search;

/// <summary>Writes search results as CSV (UTF-8 with BOM so Excel opens it correctly).</summary>
public static class CsvExporter
{
    private static readonly string[] Header = ["File name", "Folder", "Full path", "Type", "Matches", "Read by", "Modified", "First match"];

    public static void Write(TextWriter writer, string query, IEnumerable<SearchHit> hits)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(hits);
        WriteRow(writer, ["Search", query]);
        WriteRow(writer, Header);
        foreach (var hit in hits)
        {
            WriteRow(writer,
            [
                hit.Entry.FileName,
                Path.GetDirectoryName(hit.Entry.RelativePath) ?? string.Empty,
                hit.FullPath,
                DocumentTypes.DisplayName(hit.Entry.Kind),
                hit.MatchCount.ToString(CultureInfo.InvariantCulture),
                hit.Entry.Method == ExtractionMethod.Ocr ? "OCR" : "Text",
                hit.Entry.LastWriteUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                hit.Snippets.Count > 0 ? hit.Snippets[0].Text : string.Empty,
            ]);
        }
    }

    private static void WriteRow(TextWriter writer, string[] cells)
    {
        for (var i = 0; i < cells.Length; i++)
        {
            if (i > 0)
            {
                writer.Write(',');
            }

            writer.Write(Escape(cells[i]));
        }

        writer.Write("\r\n");
    }

    /// <summary>
    /// Quotes every cell and neutralises spreadsheet formulas: document text is untrusted, and a cell starting with
    /// =, +, -, @ or a control character could otherwise run as a formula when the CSV is opened in Excel.
    /// </summary>
    internal static string Escape(string value)
    {
        var safe = value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n' ? "'" + value : value;
        return "\"" + safe.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
