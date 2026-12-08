// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Xml;
using CombPilot.Core.Documents;
using CombPilot.Core.Ocr;

namespace CombPilot.Core.Extraction;

/// <summary>Reads the searchable text of a single document.</summary>
public interface IExtractionService
{
    Task<ExtractionResult> ExtractAsync(string path, ExtractionOptions options, CancellationToken cancellationToken);
}

/// <summary>
/// Chooses the reader for each document type and turns failures into an <see cref="ExtractionResult"/> the UI can
/// explain. Documents are treated as untrusted input: sizes, parts and run time are bounded.
/// </summary>
public sealed class ExtractionService(IOcrService ocr) : IExtractionService
{
    public async Task<ExtractionResult> ExtractAsync(string path, ExtractionOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        var kind = DocumentTypes.FromPath(path);
        if (kind == DocumentKind.Unsupported)
        {
            return ExtractionResult.Fail(ExtractionError.Other, "This file type is not supported.");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.Timeout);
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                return ExtractionResult.Fail(ExtractionError.NotFound, "The file no longer exists.");
            }

            if (info.Length > options.MaxFileBytes)
            {
                return ExtractionResult.Fail(ExtractionError.TooLarge, $"The file is larger than {options.MaxFileBytes / (1024 * 1024)} MB.");
            }

            // Reading the whole file up front also makes OneDrive download a cloud-only file in one step.
            var content = await ReadAllBytesAsync(path, timeout.Token).ConfigureAwait(false);

            // WaitAsync stops waiting at the time limit even if a parser is stuck inside one page; the abandoned work
            // ends on its own and its result is ignored.
            return await Task.Run(() => ExtractCoreAsync(kind, Path.GetExtension(path), content, options, timeout.Token), timeout.Token)
                .WaitAsync(timeout.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ExtractionResult.Fail(ExtractionError.TimedOut, "Reading the file took too long.");
        }
        catch (DocumentReadException ex)
        {
            return ExtractionResult.Fail(ex.Error, ex.Message);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return ExtractionResult.Fail(ExtractionError.NotFound, "The file no longer exists.");
        }
        catch (UnauthorizedAccessException)
        {
            return ExtractionResult.Fail(ExtractionError.AccessDenied, "You do not have permission to read this file.");
        }
        catch (IOException ex) when (CloudFiles.IsCloudError(ex))
        {
            return CloudFiles.IsProviderNotRunning(ex)
                ? ExtractionResult.Fail(ExtractionError.CloudProviderUnavailable, "The file is only in the cloud and OneDrive is not running.")
                : ExtractionResult.Fail(ExtractionError.CloudDownloadFailed, "OneDrive could not download the file: " + ex.Message);
        }
        catch (IOException ex)
        {
            return ExtractionResult.Fail(ExtractionError.Other, ex.Message);
        }
        catch (System.Runtime.InteropServices.COMException ex) when (ex.HResult == unchecked((int)0x80004004))
        {
            // E_ABORT from a Windows component: the read was interrupted, not the file. It is retried on the next update.
            return ExtractionResult.Fail(ExtractionError.Other, "Reading was interrupted. It will be retried the next time the index is updated.");
        }
        catch (Exception ex) when (ex is InvalidDataException or XmlException or System.Runtime.InteropServices.COMException)
        {
            return ExtractionResult.Fail(ExtractionError.Damaged, "The file is damaged or is not a valid document.");
        }
    }

    private async Task<ExtractionResult> ExtractCoreAsync(DocumentKind kind, string extension, byte[] content, ExtractionOptions options, CancellationToken cancellationToken)
    {
        switch (kind)
        {
            case DocumentKind.Pdf:
                return await ExtractPdfAsync(content, options, cancellationToken).ConfigureAwait(false);

            case DocumentKind.Word:
                return await ExtractWordAsync(content, options, cancellationToken).ConfigureAwait(false);

            case DocumentKind.Excel:
                return ExtractionResult.FromText(OpenXmlTextExtractor.ExtractExcel(new MemoryStream(content, writable: false), options.MaxCharacters, cancellationToken));

            case DocumentKind.PowerPoint:
                return ExtractionResult.FromText(OpenXmlTextExtractor.ExtractPowerPoint(new MemoryStream(content, writable: false), options.MaxCharacters, cancellationToken));

            case DocumentKind.LegacyWord:
                return ExtractionResult.FromText(LegacyWordExtractor.Extract(content, options.MaxCharacters), ExtractionMethod.Approximate);

            case DocumentKind.Text:
            case DocumentKind.Web:
                return ExtractionResult.FromText(PlainTextExtractor.Extract(content, extension, options.MaxCharacters));

            case DocumentKind.Image:
                if (!CanOcr(options))
                {
                    return ExtractionResult.NoText(OcrUnavailableReason(options));
                }

                var recognised = await ocr.RecognizeImageAsync(new MemoryStream(content, writable: false), cancellationToken).ConfigureAwait(false);
                return ExtractionResult.FromText(Truncate(recognised, options.MaxCharacters), ExtractionMethod.Ocr);

            default:
                return ExtractionResult.Fail(ExtractionError.Other, "This file type is not supported.");
        }
    }

    private async Task<ExtractionResult> ExtractPdfAsync(byte[] content, ExtractionOptions options, CancellationToken cancellationToken)
    {
        var text = PdfTextExtractor.Extract(new MemoryStream(content, writable: false), options.MaxCharacters, cancellationToken);
        if (!PdfTextExtractor.LooksScanned(text))
        {
            return ExtractionResult.FromText(text.Text);
        }

        if (!CanOcr(options))
        {
            // Keep whatever little text there is (for example a page number) but say why the rest is missing.
            return string.IsNullOrWhiteSpace(text.Text)
                ? ExtractionResult.NoText(OcrUnavailableReason(options))
                : new ExtractionResult(ExtractionMethod.Text, text.Text, ExtractionError.None, "This PDF looks scanned. " + OcrUnavailableReason(options));
        }

        var recognised = await ocr.RecognizePdfAsync(new MemoryStream(content, writable: false), options.MaxOcrPages, cancellationToken).ConfigureAwait(false);
        var combined = string.IsNullOrWhiteSpace(text.Text) ? recognised : text.Text + "\n" + recognised;
        var detail = text.Pages > options.MaxOcrPages ? $"Only the first {options.MaxOcrPages} of {text.Pages} pages were read with OCR." : null;
        return string.IsNullOrWhiteSpace(combined)
            ? ExtractionResult.NoText("No text was recognised.")
            : new ExtractionResult(ExtractionMethod.Ocr, Truncate(combined, options.MaxCharacters), ExtractionError.None, detail);
    }

    /// <summary>A Word document without text is often a pasted scan; its pictures are then read with OCR.</summary>
    private async Task<ExtractionResult> ExtractWordAsync(byte[] content, ExtractionOptions options, CancellationToken cancellationToken)
    {
        var text = OpenXmlTextExtractor.ExtractWord(new MemoryStream(content, writable: false), options.MaxCharacters, cancellationToken);
        if (!string.IsNullOrWhiteSpace(text))
        {
            return ExtractionResult.FromText(text);
        }

        var images = OpenXmlTextExtractor.ReadWordImages(new MemoryStream(content, writable: false), MaxWordImages, cancellationToken);
        if (images.Count == 0)
        {
            return ExtractionResult.NoText();
        }

        if (!CanOcr(options))
        {
            return ExtractionResult.NoText("The document contains only pictures. " + OcrUnavailableReason(options));
        }

        var builder = new BoundedTextBuilder(options.MaxCharacters);
        foreach (var image in images)
        {
            try
            {
                builder.Append(await ocr.RecognizeImageAsync(new MemoryStream(image, writable: false), cancellationToken).ConfigureAwait(false));
                builder.EndLine();
            }
            catch (DocumentReadException)
            {
                // A picture format Windows cannot decode (for example EMF) is skipped; the others are still read.
            }
        }

        return builder.Length == 0
            ? ExtractionResult.NoText("The document contains only pictures, and no text was recognised in them.")
            : new ExtractionResult(ExtractionMethod.Ocr, builder.ToString());
    }

    private const int MaxWordImages = 20;

    private bool CanOcr(ExtractionOptions options) => options.UseOcr && ocr.IsAvailable;

    private string OcrUnavailableReason(ExtractionOptions options) =>
        !options.UseOcr ? "Text recognition (OCR) is turned off in Settings." :
        !ocr.IsAvailable ? "Windows text recognition is not available on this device." :
        string.Empty;

    private static string Truncate(string text, int maxCharacters) => text.Length <= maxCharacters ? text : text[..maxCharacters];

    private static async Task<byte[]> ReadAllBytesAsync(string path, CancellationToken cancellationToken)
    {
        var stream = new FileStream(path, new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
            BufferSize = 0,
        });
        await using (stream.ConfigureAwait(false))
        {
            using var memory = new MemoryStream(stream.CanSeek ? (int)Math.Min(stream.Length, int.MaxValue) : 0);
            await stream.CopyToAsync(memory, 81920, cancellationToken).ConfigureAwait(false);
            return memory.ToArray();
        }
    }
}

/// <summary>Helpers for files managed by a cloud sync provider such as OneDrive (Windows Cloud Files API).</summary>
public static class CloudFiles
{
    // FILE_ATTRIBUTE_RECALL_ON_OPEN and FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS: the content is not on this device.
    private const FileAttributes RecallOnOpen = (FileAttributes)0x00040000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x00400000;

    // ERROR_CLOUD_FILE_PROVIDER_NOT_RUNNING; the ERROR_CLOUD_FILE_* codes span 358-400.
    private const int ProviderNotRunning = 362;

    public static bool IsCloudOnly(FileAttributes attributes) =>
        (attributes & (RecallOnOpen | RecallOnDataAccess | FileAttributes.Offline)) != 0;

    public static bool IsCloudError(IOException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var code = exception.HResult & 0xFFFF;
        return (exception.HResult & unchecked((int)0xFFFF0000)) == unchecked((int)0x80070000) && code is >= 358 and <= 400;
    }

    public static bool IsProviderNotRunning(IOException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return (exception.HResult & 0xFFFF) == ProviderNotRunning;
    }
}
