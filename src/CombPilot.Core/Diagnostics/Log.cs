// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Logging;

namespace CombPilot.Core.Diagnostics;

/// <summary>
/// Source-generated log messages for the core library. Messages carry counts, timings and error types; they never
/// include document text or search terms, because both can contain personal information.
/// </summary>
internal static partial class Log
{
    [LoggerMessage(1000, LogLevel.Information, "Indexing started: {Total} files ({Reused} unchanged, {CloudOnly} cloud-only)")]
    public static partial void IndexStarted(ILogger logger, int total, int reused, int cloudOnly);

    [LoggerMessage(1001, LogLevel.Information, "Indexing finished in {Elapsed}: {Text} with text, {Ocr} by OCR, {NoText} without text, {Failed} failed")]
    public static partial void IndexFinished(ILogger logger, TimeSpan elapsed, int text, int ocr, int noText, int failed);

    [LoggerMessage(1002, LogLevel.Information, "Indexing cancelled after {Processed} files")]
    public static partial void IndexCancelled(ILogger logger, int processed);

    [LoggerMessage(1003, LogLevel.Warning, "Could not read a document ({Kind}): {ErrorType}")]
    public static partial void ExtractionFailed(ILogger logger, string kind, string errorType);

    [LoggerMessage(1004, LogLevel.Warning, "The cloud sync provider is not available; cloud-only files could not be downloaded")]
    public static partial void CloudProviderUnavailable(ILogger logger);

    [LoggerMessage(2000, LogLevel.Warning, "The index file could not be read and will be rebuilt: {ErrorType}")]
    public static partial void IndexUnreadable(ILogger logger, string errorType);

    [LoggerMessage(2001, LogLevel.Information, "Index saved ({Entries} entries, {Bytes} bytes)")]
    public static partial void IndexSaved(ILogger logger, int entries, long bytes);

    [LoggerMessage(3000, LogLevel.Warning, "Settings file is unexpectedly large; using defaults")]
    public static partial void SettingsTooLarge(ILogger logger);

    [LoggerMessage(3001, LogLevel.Warning, "Settings could not be read; using defaults")]
    public static partial void SettingsUnreadable(ILogger logger, Exception exception);

    [LoggerMessage(4000, LogLevel.Information, "Windows OCR is available for {Language}")]
    public static partial void OcrAvailable(ILogger logger, string language);

    [LoggerMessage(4001, LogLevel.Warning, "Windows OCR is not available: no OCR language is installed")]
    public static partial void OcrUnavailable(ILogger logger);
}
