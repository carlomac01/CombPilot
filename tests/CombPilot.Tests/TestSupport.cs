// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CombPilot.Core.Documents;
using CombPilot.Core.Extraction;
using CombPilot.Core.Indexing;
using CombPilot.Core.Ocr;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace CombPilot.Tests;

/// <summary>A temporary folder deleted at the end of the test.</summary>
internal sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CombPilotTests", Guid.NewGuid().ToString("N")[..10]);
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    public string WriteText(string relativePath, string content)
    {
        var path = Combine(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public string WriteBytes(string relativePath, byte[] content)
    {
        var path = Combine(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
        return path;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

/// <summary>OCR stand-in that returns fixed text, for tests that are not about OCR itself.</summary>
internal sealed class FakeOcrService(string text = "", bool available = true) : IOcrService
{
    public int Calls { get; private set; }

    public bool IsAvailable => available;

    public string? LanguageName => available ? "Test" : null;

    public Task<string> RecognizeImageAsync(Stream image, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(text);
    }

    public Task<string> RecognizePdfAsync(Stream pdf, int maxPages, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(text);
    }
}

/// <summary>Builds small documents of each supported type, with known content.</summary>
internal static class Documents
{
    public const string WordNamespace = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    /// <summary>A .docx whose body is the given XML (inside w:body).</summary>
    public static byte[] Docx(string bodyXml, string? headerXml = null) => Zip(new Dictionary<string, string>
    {
        ["[Content_Types].xml"] = "<?xml version=\"1.0\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"/>",
        ["word/document.xml"] = $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><w:document xmlns:w=\"{WordNamespace}\"><w:body>{bodyXml}</w:body></w:document>",
        ["word/header1.xml"] = $"<?xml version=\"1.0\"?><w:hdr xmlns:w=\"{WordNamespace}\">{headerXml ?? string.Empty}</w:hdr>",
    });

    public static string Paragraph(params string[] runs) =>
        "<w:p>" + string.Concat(runs.Select(r => $"<w:r><w:t xml:space=\"preserve\">{r}</w:t></w:r>")) + "</w:p>";

    public static byte[] Xlsx(params string[] sharedStrings) => Zip(new Dictionary<string, string>
    {
        ["xl/sharedStrings.xml"] = "<?xml version=\"1.0\"?><sst xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
            + string.Concat(sharedStrings.Select(s => $"<si><t>{s}</t></si>")) + "</sst>",
        ["xl/worksheets/sheet1.xml"] = "<?xml version=\"1.0\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>"
            + "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>Inline cell text</t></is></c></row></sheetData></worksheet>",
    });

    public static byte[] Pptx(params string[] slides)
    {
        var parts = new Dictionary<string, string>();
        for (var i = 0; i < slides.Length; i++)
        {
            parts[$"ppt/slides/slide{i + 1}.xml"] = "<?xml version=\"1.0\"?><p:sld xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" "
                + "xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\"><p:cSld><p:spTree><p:sp><p:txBody>"
                + $"<a:p><a:r><a:t>{slides[i]}</a:t></a:r></a:p></p:txBody></p:sp></p:spTree></p:cSld></p:sld>";
        }

        return Zip(parts);
    }

    public static byte[] Zip(IReadOnlyDictionary<string, string> parts)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in parts)
            {
                var entry = archive.CreateEntry(name);
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                writer.Write(content);
            }
        }

        return buffer.ToArray();
    }

    /// <summary>A PDF with a real text layer, one page per string.</summary>
    public static byte[] PdfWithText(params string[] pageLines)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var page in pageLines)
        {
            var p = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
            var y = 760.0;
            foreach (var line in page.Split('\n'))
            {
                p.AddText(line, 12, new UglyToad.PdfPig.Core.PdfPoint(72, y), font);
                y -= 18;
            }
        }

        return builder.Build();
    }

    /// <summary>A PDF that contains only a picture of the text (like a scanned letter), with no text layer.</summary>
    public static byte[] ScannedPdf(string text)
    {
        var png = RenderTextPng(text, 1700, 400, 64);
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        page.AddPng(png, new UglyToad.PdfPig.Core.PdfRectangle(36, 600, 36 + 520, 600 + 122));
        return builder.Build();
    }

    /// <summary>Renders black text on white with WPF, for OCR tests.</summary>
    public static byte[] RenderTextPng(string text, int width, int height, double fontSize)
    {
        byte[]? result = null;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
                    var formatted = new FormattedText(
                        text,
                        System.Globalization.CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight,
                        new Typeface("Arial"),
                        fontSize,
                        Brushes.Black,
                        1.0);
                    dc.DrawText(formatted, new Point(40, (height - formatted.Height) / 2));
                }

                var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream = new MemoryStream();
                encoder.Save(stream);
                result = stream.ToArray();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return failure is null ? result! : throw new InvalidOperationException("Rendering failed.", failure);
    }

    public static DocumentIndex Index(string folder, params IndexEntry[] entries) => new()
    {
        Folder = folder,
        IncludeSubfolders = true,
        UpdatedUtc = DateTimeOffset.UtcNow,
        Entries = entries,
    };

    public static IndexEntry Entry(string relativePath, string text, ExtractionMethod method = ExtractionMethod.Text) => new()
    {
        RelativePath = relativePath,
        Text = text,
        Method = method,
        Kind = DocumentTypes.FromPath(relativePath),
        Length = text.Length,
        LastWriteUtcTicks = new DateTime(2026, 1, 23, 0, 0, 0, DateTimeKind.Utc).Ticks,
    };
}
