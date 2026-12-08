// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Text.Json.Serialization;
using CombPilot.Core.Documents;
using CombPilot.Core.Extraction;

namespace CombPilot.Core.Indexing;

/// <summary>The extracted text and metadata of one document.</summary>
public sealed record IndexEntry
{
    /// <summary>Path relative to the indexed folder.</summary>
    public required string RelativePath { get; init; }

    public long Length { get; init; }

    public long LastWriteUtcTicks { get; init; }

    public DocumentKind Kind { get; init; }

    public ExtractionMethod Method { get; init; }

    public ExtractionError Error { get; init; }

    /// <summary>User-facing explanation (why a file has no text or could not be read).</summary>
    public string? Detail { get; init; }

    /// <summary>True when OCR was enabled when this entry was created (so turning OCR on later re-reads it).</summary>
    public bool OcrEnabled { get; init; }

    public string Text { get; init; } = string.Empty;

    [JsonIgnore]
    public string FileName => Path.GetFileName(RelativePath);

    [JsonIgnore]
    public DateTime LastWriteUtc => new(LastWriteUtcTicks, DateTimeKind.Utc);

    [JsonIgnore]
    public bool HasText => Method is ExtractionMethod.Text or ExtractionMethod.Ocr or ExtractionMethod.Approximate;
}

/// <summary>The searchable index of one folder.</summary>
public sealed record DocumentIndex
{
    /// <summary>Increase when the file format changes; older indexes are discarded.</summary>
    public const int CurrentFormatVersion = 1;

    /// <summary>Increase when text extraction changes, so existing entries are read again.</summary>
    public const int CurrentExtractorVersion = 1;

    public int FormatVersion { get; init; } = CurrentFormatVersion;

    public int ExtractorVersion { get; init; } = CurrentExtractorVersion;

    public required string Folder { get; init; }

    public bool IncludeSubfolders { get; init; }

    public DateTimeOffset UpdatedUtc { get; init; }

    public IReadOnlyList<IndexEntry> Entries { get; init; } = [];

    public string FullPathOf(IndexEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Path.Combine(Folder, entry.RelativePath);
    }
}

/// <summary>Counts shown in the UI for an index.</summary>
public sealed record IndexStatistics(int Total, int WithText, int ByOcr, int NoText, int Failed)
{
    public static IndexStatistics From(DocumentIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);
        var entries = index.Entries;
        return new IndexStatistics(
            entries.Count,
            entries.Count(e => e.Method is ExtractionMethod.Text or ExtractionMethod.Approximate),
            entries.Count(e => e.Method == ExtractionMethod.Ocr),
            entries.Count(e => e.Method == ExtractionMethod.NoText),
            entries.Count(e => e.Method == ExtractionMethod.Failed));
    }

    public int NotSearchable => NoText + Failed;
}

/// <summary>What to index.</summary>
public sealed record IndexRequest(string Folder, bool IncludeSubfolders, ExtractionOptions Extraction, bool Rebuild = false);

/// <summary>Progress of an index update.</summary>
public sealed record IndexProgress(int Total, int Completed, int Reused, int Failed, string? CurrentFile, bool CloudProviderUnavailable)
{
    public int ToRead => Total - Reused;

    public int Read => Completed - Reused;
}

/// <summary>The outcome of an index update.</summary>
public sealed record IndexUpdateResult(DocumentIndex Index, int Read, int Reused, bool Cancelled, bool CloudProviderUnavailable, TimeSpan Elapsed);
