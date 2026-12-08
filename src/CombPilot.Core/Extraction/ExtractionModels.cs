// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

namespace CombPilot.Core.Extraction;

/// <summary>How the text of a document was obtained.</summary>
public enum ExtractionMethod
{
    /// <summary>The document's own text layer.</summary>
    Text,

    /// <summary>Recognised from page images with Windows OCR.</summary>
    Ocr,

    /// <summary>Best-effort recovery from a legacy binary format; formatting artefacts are possible.</summary>
    Approximate,

    /// <summary>The document was read but contains no text (or OCR is off / unavailable).</summary>
    NoText,

    /// <summary>The document could not be read; see the error.</summary>
    Failed,
}

/// <summary>Why a document could not be read, so the UI can give useful advice.</summary>
public enum ExtractionError
{
    None,
    CloudProviderUnavailable,
    CloudDownloadFailed,
    PasswordProtected,
    TooLarge,
    Damaged,
    AccessDenied,
    NotFound,
    TimedOut,
    Other,
}

public sealed record ExtractionResult(ExtractionMethod Method, string Text, ExtractionError Error = ExtractionError.None, string? Detail = null)
{
    public static ExtractionResult FromText(string text, ExtractionMethod method = ExtractionMethod.Text) =>
        string.IsNullOrWhiteSpace(text) ? new(ExtractionMethod.NoText, string.Empty) : new(method, text);

    public static ExtractionResult NoText(string? detail = null) => new(ExtractionMethod.NoText, string.Empty, ExtractionError.None, detail);

    public static ExtractionResult Fail(ExtractionError error, string? detail = null) => new(ExtractionMethod.Failed, string.Empty, error, detail);
}

/// <summary>Options for reading a single document.</summary>
public sealed record ExtractionOptions
{
    /// <summary>Use Windows OCR for images and PDFs without a text layer.</summary>
    public bool UseOcr { get; init; } = true;

    /// <summary>Files larger than this are skipped.</summary>
    public long MaxFileBytes { get; init; } = 256L * 1024 * 1024;

    /// <summary>At most this many PDF pages are recognised with OCR per document.</summary>
    public int MaxOcrPages { get; init; } = 50;

    /// <summary>Extracted text is truncated to this many characters per document.</summary>
    public int MaxCharacters { get; init; } = 4 * 1024 * 1024;

    /// <summary>A document taking longer than this to read is abandoned.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(3);
}

/// <summary>Thrown by extractors for a document that is invalid in a way the user should know about.</summary>
public sealed class DocumentReadException : Exception
{
    public DocumentReadException()
    {
    }

    public DocumentReadException(string message)
        : base(message)
    {
    }

    public DocumentReadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public ExtractionError Error { get; init; } = ExtractionError.Damaged;
}
