// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using CombPilot.Core.Extraction;
using CombPilot.Core.Ocr;

namespace CombPilot.Tests.Core;

public sealed class ExtractionTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly ExtractionService _service = new(new FakeOcrService("recognised text"));
    private static readonly ExtractionOptions Options = new();

    public void Dispose() => _temp.Dispose();

    private Task<ExtractionResult> Extract(string name, byte[] content, ExtractionService? service = null, ExtractionOptions? options = null) =>
        (service ?? _service).ExtractAsync(_temp.WriteBytes(name, content), options ?? Options, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Docx_JoinsRunsSplitAcrossFormatting_AndReadsHeaders()
    {
        var docx = Documents.Docx(
            Documents.Paragraph("the Phase ", "2 Re", "view") + Documents.Paragraph("Second paragraph"),
            headerXml: Documents.Paragraph("Report header"));

        var result = await Extract("letter.docx", docx);

        Assert.Equal(ExtractionMethod.Text, result.Method);
        Assert.Contains("the Phase 2 Review\nSecond paragraph", result.Text, StringComparison.Ordinal);
        Assert.Contains("Report header", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Docx_TextBoxes_AreIncluded()
    {
        var body = "<w:p><w:r><w:pict><w:txbxContent>" + Documents.Paragraph("Text box words") + "</w:txbxContent></w:pict></w:r></w:p>";
        var result = await Extract("textbox.docx", Documents.Docx(body));
        Assert.Contains("Text box words", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Docx_WithOnlyAPicture_IsReadWithOcr()
    {
        var parts = new Dictionary<string, string>
        {
            ["word/document.xml"] = $"<?xml version=\"1.0\"?><w:document xmlns:w=\"{Documents.WordNamespace}\"><w:body><w:p><w:r><w:drawing/></w:r></w:p></w:body></w:document>",
        };
        var docx = Documents.Zip(parts);
        using (var buffer = new MemoryStream())
        {
            buffer.Write(docx);
            using (var archive = new System.IO.Compression.ZipArchive(buffer, System.IO.Compression.ZipArchiveMode.Update, leaveOpen: true))
            {
                using var image = archive.CreateEntry("word/media/image1.png").Open();
                image.Write(Documents.RenderTextPng("x", 40, 40, 20));
            }

            docx = buffer.ToArray();
        }

        var withOcr = await Extract("scan.docx", docx, new ExtractionService(new FakeOcrService("Phase 2 Review")));
        var withoutOcr = await Extract("scan2.docx", docx, options: Options with { UseOcr = false });

        Assert.Equal(ExtractionMethod.Ocr, withOcr.Method);
        Assert.Contains("Phase 2 Review", withOcr.Text, StringComparison.Ordinal);
        Assert.Equal(ExtractionMethod.NoText, withoutOcr.Method);
        Assert.Contains("only pictures", withoutOcr.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Docx_WithDoctype_IsRejectedAsDamaged()
    {
        // External entities (XXE) must never be resolved; a DTD is refused outright.
        var parts = new Dictionary<string, string>
        {
            ["word/document.xml"] = "<?xml version=\"1.0\"?><!DOCTYPE d [<!ENTITY x SYSTEM \"file:///C:/Windows/win.ini\">]>"
                + $"<w:document xmlns:w=\"{Documents.WordNamespace}\"><w:body><w:p><w:r><w:t>&x;</w:t></w:r></w:p></w:body></w:document>",
        };

        var result = await Extract("xxe.docx", Documents.Zip(parts));

        Assert.Equal(ExtractionMethod.Failed, result.Method);
        Assert.Equal(ExtractionError.Damaged, result.Error);
    }

    [Fact]
    public async Task NotAZip_IsReportedAsDamaged()
    {
        var result = await Extract("broken.docx", "this is not a zip file"u8.ToArray());
        Assert.Equal(ExtractionError.Damaged, result.Error);
    }

    [Fact]
    public async Task Xlsx_ReadsSharedAndInlineStrings()
    {
        var result = await Extract("book.xlsx", Documents.Xlsx("Project list", "Phase 2 Review RSVP"));
        Assert.Contains("Phase 2 Review RSVP", result.Text, StringComparison.Ordinal);
        Assert.Contains("Inline cell text", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pptx_ReadsSlidesInOrder()
    {
        var result = await Extract("deck.pptx", Documents.Pptx("First slide", "Second slide"));
        Assert.True(result.Text.IndexOf("First slide", StringComparison.Ordinal) < result.Text.IndexOf("Second slide", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Pdf_TextLayer_IsRead()
    {
        var pdf = Documents.PdfWithText("Hello team,\nThe Phase 2 Review will be held on Wednesday.", "Page two text");

        var result = await Extract("letter.pdf", pdf);

        Assert.Equal(ExtractionMethod.Text, result.Method);
        Assert.Contains("Phase 2 Review", result.Text, StringComparison.Ordinal);
        Assert.Contains("Page two text", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pdf_WithoutTextLayer_UsesOcr()
    {
        var ocr = new FakeOcrService("Phase 2 Review from OCR");
        var result = await Extract("scan.pdf", Documents.ScannedPdf("anything"), new ExtractionService(ocr));

        Assert.Equal(ExtractionMethod.Ocr, result.Method);
        Assert.Equal(1, ocr.Calls);
        Assert.Contains("from OCR", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pdf_WithoutTextLayer_AndOcrOff_ExplainsWhy()
    {
        var ocr = new FakeOcrService("unused");
        var result = await Extract("scan.pdf", Documents.ScannedPdf("anything"), new ExtractionService(ocr), Options with { UseOcr = false });

        Assert.Equal(ExtractionMethod.NoText, result.Method);
        Assert.Contains("turned off", result.Detail, StringComparison.Ordinal);
        Assert.Equal(0, ocr.Calls);
    }

    [Fact]
    public async Task NotAPdf_IsReportedAsDamaged()
    {
        var result = await Extract("fake.pdf", "%PDF-1.7 garbage"u8.ToArray());
        Assert.Equal(ExtractionMethod.Failed, result.Method);
        Assert.Equal(ExtractionError.Damaged, result.Error);
    }

    [Fact]
    public async Task Image_UsesOcr_WhenAvailable_OtherwiseNoText()
    {
        var png = Documents.RenderTextPng("x", 50, 50, 20);
        var withOcr = await Extract("a.png", png);
        var withoutOcr = await Extract("b.png", png, new ExtractionService(new FakeOcrService(available: false)));

        Assert.Equal(ExtractionMethod.Ocr, withOcr.Method);
        Assert.Equal(ExtractionMethod.NoText, withoutOcr.Method);
        Assert.Contains("not available", withoutOcr.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TooLargeFiles_AreSkipped()
    {
        var result = await Extract("big.txt", new byte[2048], options: Options with { MaxFileBytes = 1024 });
        Assert.Equal(ExtractionError.TooLarge, result.Error);
    }

    [Fact]
    public async Task SlowDocument_TimesOut()
    {
        var service = new ExtractionService(new SlowOcrService());
        var result = await Extract("slow.png", Documents.RenderTextPng("x", 40, 40, 20), service, Options with { Timeout = TimeSpan.FromMilliseconds(300) });
        Assert.Equal(ExtractionError.TimedOut, result.Error);
    }

    private sealed class SlowOcrService : IOcrService
    {
        public bool IsAvailable => true;

        public string? LanguageName => "Test";

        // Ignores cancellation, like a parser stuck inside one page.
        public Task<string> RecognizeImageAsync(Stream image, CancellationToken cancellationToken) => Task.Run(() =>
        {
            Thread.Sleep(3000);
            return "late";
        }, CancellationToken.None);

        public Task<string> RecognizePdfAsync(Stream pdf, int maxPages, CancellationToken cancellationToken) => RecognizeImageAsync(pdf, cancellationToken);
    }

    [Fact]
    public async Task MissingFile_IsReported()
    {
        var result = await _service.ExtractAsync(_temp.Combine("missing.pdf"), Options, TestContext.Current.CancellationToken);
        Assert.Equal(ExtractionError.NotFound, result.Error);
    }

    [Fact]
    public async Task Text_IsTruncatedToTheLimit()
    {
        var result = await Extract("long.txt", Encoding.UTF8.GetBytes(new string('a', 5000)), options: Options with { MaxCharacters = 100 });
        Assert.Equal(100, result.Text.Length);
    }

    [Fact]
    public async Task LegacyDoc_RecoversUtf16Text()
    {
        var bytes = new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0, 1, 2, 3 }
            .Concat(Encoding.Unicode.GetBytes("Phase 2 Review invitation"))
            .Concat(new byte[] { 0, 0, 1, 2, 255, 254 })
            .ToArray();

        var result = await Extract("old.doc", bytes);

        Assert.Equal(ExtractionMethod.Approximate, result.Method);
        Assert.Contains("Phase 2 Review invitation", result.Text, StringComparison.Ordinal);
    }
}

public sealed class PlainTextExtractorTests
{
    [Fact]
    public void Decode_UsesBom_ThenUtf8_ThenLatin1()
    {
        Assert.Equal("café", PlainTextExtractor.Decode([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("café")]));
        Assert.Equal("café", PlainTextExtractor.Decode(Encoding.UTF8.GetBytes("café")));
        Assert.Equal("café", PlainTextExtractor.Decode([(byte)'c', (byte)'a', (byte)'f', 0xE9]));
        Assert.Equal("hi", PlainTextExtractor.Decode([0xFF, 0xFE, .. Encoding.Unicode.GetBytes("hi")]));
    }

    [Fact]
    public void Html_IsReducedToText()
    {
        var text = PlainTextExtractor.StripMarkup("<html><style>p{}</style><script>alert(1)</script><p>Phase 2 <b>Review</b> &amp; summary</p></html>");
        Assert.DoesNotContain("alert", text, StringComparison.Ordinal);
        Assert.Matches(@"Phase 2\s+Review\s+& summary", text);
    }

    [Fact]
    public void Rtf_ControlWordsAreRemoved()
    {
        var text = PlainTextExtractor.StripRtf(@"{\rtf1\ansi{\fonttbl\f0\fswiss Helvetica;}\f0\pard Phase 2 \b Review\b0\par caf\'e9}");
        Assert.Contains("Phase 2 Review", text, StringComparison.Ordinal);
        Assert.Contains("café", text, StringComparison.Ordinal);
    }

    [Fact]
    public void QuotedPrintable_SoftBreaksAreJoined()
    {
        var text = PlainTextExtractor.DecodeQuotedPrintableIfDeclared("Content-Transfer-Encoding: quoted-printable\r\n\r\nPhase 2 Re=\r\nview caf=C3=A9");
        Assert.Contains("Phase 2 Review", text, StringComparison.Ordinal);
    }
}

public sealed class LimitedReadStreamTests
{
    [Fact]
    public void ReadingPastTheLimit_Throws()
    {
        using var stream = new LimitedReadStream(new MemoryStream(new byte[100]), 50);
        var buffer = new byte[100];
        var error = Assert.Throws<DocumentReadException>(() => stream.ReadExactly(buffer));
        Assert.Equal(ExtractionError.TooLarge, error.Error);
    }
}

/// <summary>Runs the real Windows OCR engine. Skipped on devices without an OCR language.</summary>
public sealed class WindowsOcrTests : IDisposable
{
    private readonly WindowsOcrService _ocr = new(NullLogger<WindowsOcrService>.Instance);
    private readonly TempDirectory _temp = new();

    public void Dispose()
    {
        _ocr.Dispose();
        _temp.Dispose();
    }

    [Fact]
    public async Task Image_IsRecognised()
    {
        Assert.SkipUnless(_ocr.IsAvailable, "No Windows OCR language is installed.");
        var png = Documents.RenderTextPng("Phase 2 Review", 1400, 300, 72);

        var text = await _ocr.RecognizeImageAsync(new MemoryStream(png), TestContext.Current.CancellationToken);

        Assert.Matches(@"(?i)Phase\s*2\s*Review", text);
    }

    [Fact]
    public async Task ConcurrentRecognitions_AllSucceed()
    {
        // Regression: a shared OcrEngine aborted (E_ABORT) one recognition when another started.
        Assert.SkipUnless(_ocr.IsAvailable, "No Windows OCR language is installed.");
        var png = Documents.RenderTextPng("Phase 2 Review", 1400, 300, 72);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            Task.Run(() => _ocr.RecognizeImageAsync(new MemoryStream(png), TestContext.Current.CancellationToken), TestContext.Current.CancellationToken)));

        Assert.All(results, text => Assert.Matches(@"(?i)Phase\s*2\s*Review", text));
    }

    [Fact]
    public async Task ScannedPdf_IsRecognisedEndToEnd()
    {
        Assert.SkipUnless(_ocr.IsAvailable, "No Windows OCR language is installed.");
        var service = new ExtractionService(_ocr);
        var path = _temp.WriteBytes("scan.pdf", Documents.ScannedPdf("Phase 2 Review"));

        var result = await service.ExtractAsync(path, new ExtractionOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(ExtractionMethod.Ocr, result.Method);
        Assert.Matches(@"(?i)Phase\s*2\s*Review", result.Text);
    }

    [Fact]
    public async Task DamagedImage_IsReported()
    {
        Assert.SkipUnless(_ocr.IsAvailable, "No Windows OCR language is installed.");
        var service = new ExtractionService(_ocr);
        var path = _temp.WriteBytes("bad.png", "not an image"u8.ToArray());

        var result = await service.ExtractAsync(path, new ExtractionOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(ExtractionError.Damaged, result.Error);
    }
}
