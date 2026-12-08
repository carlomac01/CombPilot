// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.Extensions.Logging;
using CombPilot.Core.Diagnostics;
using CombPilot.Core.Extraction;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace CombPilot.Core.Ocr;

/// <summary>Optical character recognition for images and scanned PDFs.</summary>
public interface IOcrService
{
    bool IsAvailable { get; }

    /// <summary>Display name of the recognition language, or null when OCR is unavailable.</summary>
    string? LanguageName { get; }

    Task<string> RecognizeImageAsync(Stream image, CancellationToken cancellationToken);

    Task<string> RecognizePdfAsync(Stream pdf, int maxPages, CancellationToken cancellationToken);
}

/// <summary>
/// OCR with the engine built into Windows (Windows.Media.Ocr). PDF pages are rendered with Windows.Data.Pdf, also part
/// of Windows, so no third-party OCR component or model is redistributed. Recognition uses the user's Windows
/// language settings; the engine runs entirely on the device.
/// </summary>
public sealed class WindowsOcrService : IOcrService, IDisposable
{
    /// <summary>PDF pages are rendered at this resolution for recognition (dots per inch).</summary>
    private const double RenderDpi = 250;

    /// <summary>Recognitions that may run at once. OCR is CPU-heavy; two keep the app responsive on small devices.</summary>
    private const int Concurrency = 2;

    private readonly OcrEngine? _engine;
    private readonly SemaphoreSlim _gate = new(Concurrency, Concurrency);

    // An OcrEngine aborts (E_ABORT) a recognition when another starts on the same instance, so each concurrent
    // recognition borrows its own engine from this fixed pool. Reusing a few long-lived engines (rather than creating
    // one per page) also avoids leaving many WinRT objects to be released during process shutdown.
    private readonly System.Collections.Concurrent.ConcurrentBag<OcrEngine> _engines = [];

    public WindowsOcrService(ILogger<WindowsOcrService> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        try
        {
            _engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (_engine is null && OcrEngine.AvailableRecognizerLanguages.Count > 0)
            {
                _engine = OcrEngine.TryCreateFromLanguage(OcrEngine.AvailableRecognizerLanguages[0]);
            }
        }
        catch (COMException)
        {
            _engine = null;
        }

        if (_engine is not null)
        {
            _engines.Add(_engine);
            for (var i = 1; i < Concurrency; i++)
            {
                _engines.Add(OcrEngine.TryCreateFromLanguage(_engine.RecognizerLanguage) ?? _engine);
            }
        }

        LanguageName = _engine?.RecognizerLanguage.DisplayName;
        if (LanguageName is null)
        {
            Log.OcrUnavailable(logger);
        }
        else
        {
            Log.OcrAvailable(logger, LanguageName);
        }
    }

    public bool IsAvailable => _engine is not null;

    public string? LanguageName { get; }

    public async Task<string> RecognizeImageAsync(Stream image, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(image);
        var engine = _engine ?? throw new InvalidOperationException("Windows OCR is not available.");
        using var source = await CopyToRandomAccessStreamAsync(image, cancellationToken).ConfigureAwait(false);
        BitmapDecoder decoder;
        try
        {
            decoder = await BitmapDecoder.CreateAsync(source).AsTask(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is COMException or ArgumentException)
        {
            throw new DocumentReadException("The image could not be decoded.", ex) { Error = ExtractionError.Damaged };
        }

        using var bitmap = await DecodeForOcrAsync(decoder, cancellationToken).ConfigureAwait(false);
        return await RecognizeAsync(engine, bitmap, cancellationToken).ConfigureAwait(false);
    }

    public async Task<string> RecognizePdfAsync(Stream pdf, int maxPages, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        var engine = _engine ?? throw new InvalidOperationException("Windows OCR is not available.");
        using var source = await CopyToRandomAccessStreamAsync(pdf, cancellationToken).ConfigureAwait(false);

        PdfDocument document;
        try
        {
            document = await PdfDocument.LoadFromStreamAsync(source).AsTask(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or UnauthorizedAccessException)
        {
            var passwordProtected = ex is UnauthorizedAccessException || ex.HResult == unchecked((int)0x8007052B);
            throw new DocumentReadException(passwordProtected ? "The PDF is password-protected." : "The PDF could not be rendered.", ex)
            {
                Error = passwordProtected ? ExtractionError.PasswordProtected : ExtractionError.Damaged,
            };
        }

        if (document.IsPasswordProtected)
        {
            throw new DocumentReadException("The PDF is password-protected.") { Error = ExtractionError.PasswordProtected };
        }

        var builder = new BoundedTextBuilder(int.MaxValue);
        var pageCount = (int)Math.Min(document.PageCount, (uint)Math.Max(1, maxPages));
        for (uint index = 0; index < pageCount; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var page = document.GetPage(index);
            using var rendered = new InMemoryRandomAccessStream();

            // Page.Size is in device-independent pixels (1/96 inch); scale up to RenderDpi within the OCR size limit.
            var scale = RenderDpi / 96.0;
            var maxDimension = OcrEngine.MaxImageDimension;
            scale = Math.Min(scale, Math.Min(maxDimension / Math.Max(1, page.Size.Width), maxDimension / Math.Max(1, page.Size.Height)));
            var options = new PdfPageRenderOptions
            {
                DestinationWidth = (uint)Math.Max(1, Math.Floor(page.Size.Width * scale)),
                DestinationHeight = (uint)Math.Max(1, Math.Floor(page.Size.Height * scale)),
                BackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255),
            };
            await page.RenderToStreamAsync(rendered, options).AsTask(cancellationToken).ConfigureAwait(false);
            rendered.Seek(0);

            var decoder = await BitmapDecoder.CreateAsync(rendered).AsTask(cancellationToken).ConfigureAwait(false);
            using var bitmap = await DecodeForOcrAsync(decoder, cancellationToken).ConfigureAwait(false);
            builder.Append(await RecognizeAsync(engine, bitmap, cancellationToken).ConfigureAwait(false));
            builder.EndLine();
            builder.Append('\n');
        }

        return builder.ToString();
    }

    public void Dispose() => _gate.Dispose();

    private async Task<string> RecognizeAsync(OcrEngine engine, SoftwareBitmap bitmap, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        // The gate guarantees an engine is free; the fallback is only reached if the pool could not be filled.
        var worker = _engines.TryTake(out var pooled) ? pooled : engine;
        try
        {
            var result = await worker.RecognizeAsync(bitmap).AsTask(cancellationToken).ConfigureAwait(false);
            return string.Join('\n', result.Lines.Select(line => line.Text));
        }
        finally
        {
            if (pooled is not null)
            {
                _engines.Add(pooled);
            }

            _gate.Release();
        }
    }

    private static async Task<SoftwareBitmap> DecodeForOcrAsync(BitmapDecoder decoder, CancellationToken cancellationToken)
    {
        var transform = new BitmapTransform();
        var maxDimension = OcrEngine.MaxImageDimension;
        var width = decoder.OrientedPixelWidth;
        var height = decoder.OrientedPixelHeight;
        if (width > maxDimension || height > maxDimension)
        {
            var scale = Math.Min((double)maxDimension / width, (double)maxDimension / height);
            transform.ScaledWidth = (uint)Math.Max(1, Math.Floor(decoder.PixelWidth * scale));
            transform.ScaledHeight = (uint)Math.Max(1, Math.Floor(decoder.PixelHeight * scale));
            transform.InterpolationMode = BitmapInterpolationMode.Fant;
        }

        return await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            transform,
            ExifOrientationMode.RespectExifOrientation,
            ColorManagementMode.DoNotColorManage).AsTask(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Copies the source into memory so the Windows decoders get a seekable, fully owned stream.</summary>
    private static async Task<InMemoryRandomAccessStream> CopyToRandomAccessStreamAsync(Stream source, CancellationToken cancellationToken)
    {
        byte[] bytes;
        using (var copy = new MemoryStream())
        {
            await source.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);
            bytes = copy.ToArray();
        }

        var memory = new InMemoryRandomAccessStream();
        try
        {
            await memory.WriteAsync(bytes.AsBuffer()).AsTask(cancellationToken).ConfigureAwait(false);
            memory.Seek(0);
            return memory;
        }
        catch
        {
            memory.Dispose();
            throw;
        }
    }
}
