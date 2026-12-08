// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Frozen;

namespace CombPilot.Core.Documents;

/// <summary>The kinds of document CombPilot can read.</summary>
public enum DocumentKind
{
    Unsupported,
    Pdf,
    Word,
    LegacyWord,
    Excel,
    PowerPoint,
    Text,
    Web,
    Image,
}

/// <summary>Maps file extensions to document kinds. Only these files are indexed or opened by CombPilot.</summary>
public static class DocumentTypes
{
    private static readonly FrozenDictionary<string, DocumentKind> Map = new Dictionary<string, DocumentKind>(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = DocumentKind.Pdf,
        [".docx"] = DocumentKind.Word,
        [".docm"] = DocumentKind.Word,
        [".dotx"] = DocumentKind.Word,
        [".doc"] = DocumentKind.LegacyWord,
        [".xlsx"] = DocumentKind.Excel,
        [".xlsm"] = DocumentKind.Excel,
        [".pptx"] = DocumentKind.PowerPoint,
        [".pptm"] = DocumentKind.PowerPoint,
        [".txt"] = DocumentKind.Text,
        [".csv"] = DocumentKind.Text,
        [".tsv"] = DocumentKind.Text,
        [".md"] = DocumentKind.Text,
        [".log"] = DocumentKind.Text,
        [".json"] = DocumentKind.Text,
        [".eml"] = DocumentKind.Text,
        [".rtf"] = DocumentKind.Text,
        [".htm"] = DocumentKind.Web,
        [".html"] = DocumentKind.Web,
        [".xml"] = DocumentKind.Web,
        [".png"] = DocumentKind.Image,
        [".jpg"] = DocumentKind.Image,
        [".jpeg"] = DocumentKind.Image,
        [".bmp"] = DocumentKind.Image,
        [".gif"] = DocumentKind.Image,
        [".tif"] = DocumentKind.Image,
        [".tiff"] = DocumentKind.Image,
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    public static IEnumerable<string> SupportedExtensions => Map.Keys;

    public static DocumentKind FromPath(string path)
    {
        var extension = Path.GetExtension(path);
        return extension.Length > 0 && Map.TryGetValue(extension, out var kind) ? kind : DocumentKind.Unsupported;
    }

    public static bool IsSupported(string path) => FromPath(path) != DocumentKind.Unsupported;

    public static string DisplayName(DocumentKind kind) => kind switch
    {
        DocumentKind.Pdf => "PDF",
        DocumentKind.Word => "Word",
        DocumentKind.LegacyWord => "Word 97-2003",
        DocumentKind.Excel => "Excel",
        DocumentKind.PowerPoint => "PowerPoint",
        DocumentKind.Text => "Text",
        DocumentKind.Web => "Web page",
        DocumentKind.Image => "Image",
        _ => "Other",
    };

    /// <summary>The groups offered in the file-type filter.</summary>
    public static DocumentKind[] KindsInGroup(DocumentGroup group) => group switch
    {
        DocumentGroup.Pdf => [DocumentKind.Pdf],
        DocumentGroup.Word => [DocumentKind.Word, DocumentKind.LegacyWord],
        DocumentGroup.Spreadsheets => [DocumentKind.Excel],
        DocumentGroup.Presentations => [DocumentKind.PowerPoint],
        DocumentGroup.Text => [DocumentKind.Text, DocumentKind.Web],
        DocumentGroup.Images => [DocumentKind.Image],
        _ => [],
    };
}

/// <summary>File-type filter choices.</summary>
public enum DocumentGroup
{
    All,
    Pdf,
    Word,
    Spreadsheets,
    Presentations,
    Text,
    Images,
}
