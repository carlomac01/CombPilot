// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

// Generates CombPilot's original artwork: a paper page of text lines with a magnifying lens over a highlighted line,
// on a navy tile with a muted blue sphere. The colours follow the README artwork (docs/images/src/theme.css): sand
// paper, muted blue spheres and a navy stage. The design is defined entirely by the geometry below, so its provenance
// is this file.

using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CombPilot.Tools.AssetGenerator;

internal static class Program
{
    // Palette shared with docs/images/src/theme.css.
    private static readonly Color Navy = Color.FromRgb(0x1E, 0x2C, 0x3A);
    private static readonly Color NavyLight = Color.FromRgb(0x27, 0x3A, 0x4D);
    private static readonly Color Blue = Color.FromRgb(0x3F, 0x64, 0x85);
    private static readonly Color BlueLight = Color.FromRgb(0x55, 0x7A, 0x9B);
    private static readonly Color Mist = Color.FromRgb(0xA9, 0xBC, 0xCB);
    private static readonly Color Paper = Color.FromRgb(0xF4, 0xEF, 0xE3);
    private static readonly Color Line = Color.FromRgb(0xCF, 0xC5, 0xB0);
    private static readonly Color Muted = Color.FromRgb(0x6E, 0x6A, 0x5C);
    private static readonly Color Ink = Color.FromRgb(0x2B, 0x2A, 0x25);

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length is < 1 or > 2)
        {
            Console.Error.WriteLine("Usage: AssetGenerator <app assets folder> [installer art folder]");
            return 2;
        }

        var output = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(output);

        Save(RenderIcon(256), Path.Combine(output, "AppIcon.png"));
        Save(RenderIcon(88), Path.Combine(output, "Square44x44Logo.scale-200.png"));
        Save(RenderIcon(48, plated: false), Path.Combine(output, "Square44x44Logo.targetsize-48_altform-unplated.png"));
        Save(RenderIcon(24, plated: false), Path.Combine(output, "Square44x44Logo.targetsize-24_altform-unplated.png"));
        Save(RenderIcon(300), Path.Combine(output, "Square150x150Logo.scale-200.png"));
        Save(RenderIcon(100), Path.Combine(output, "StoreLogo.scale-200.png"));
        Save(RenderWide(620, 300), Path.Combine(output, "Wide310x150Logo.scale-200.png"));
        Save(RenderWide(1240, 600), Path.Combine(output, "SplashScreen.scale-200.png"));

        WriteIco(Path.Combine(output, "AppIcon.ico"), [16, 20, 24, 32, 40, 48, 64, 256]);

        Console.WriteLine($"Assets written to {output}");

        if (args.Length == 2)
        {
            WriteInstallerArt(Path.GetFullPath(args[1]));
        }

        return 0;
    }

    /// <summary>Artwork for the .msi dialogs (24-bit BMP, sizes fixed by WixUI) and the Setup.exe window.</summary>
    private static void WriteInstallerArt(string output)
    {
        Directory.CreateDirectory(output);

        // Welcome and finish dialogs: navy band on the left with the icon; the text sits on white on the right.
        var dialog = new DrawingVisual();
        using (var dc = dialog.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 493, 312));
            var band = new LinearGradientBrush(NavyLight, Navy, new Point(0, 0), new Point(0, 1));
            band.Freeze();
            dc.DrawRectangle(band, null, new Rect(0, 0, 164, 312));
            DrawIcon(dc, new Rect(32, 40, 100, 100), plated: false);
        }

        SaveBmp(Rasterise(dialog, 493, 312), Path.Combine(output, "WixUIDialog.bmp"));

        // Banner above the progress page: white, with the icon on the right and a thin rule along the bottom.
        var banner = new DrawingVisual();
        using (var dc = banner.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 493, 58));
            DrawIcon(dc, new Rect(441, 7, 44, 44), plated: true);
            dc.DrawRectangle(Solid(Line), null, new Rect(0, 57, 493, 1));
        }

        SaveBmp(Rasterise(banner, 493, 58), Path.Combine(output, "WixUIBanner.bmp"));
        Save(RenderIcon(64), Path.Combine(output, "SetupLogo.png"));
    }

    private static void SaveBmp(BitmapSource bitmap, string path)
    {
        // Windows Installer dialogs show 24-bit bitmaps reliably, so drop the alpha channel.
        var encoder = new BmpBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(bitmap, PixelFormats.Bgr24, null, 0)));
        using var stream = File.Create(path);
        encoder.Save(stream);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {Path.GetFileName(path)} ({bitmap.PixelWidth}x{bitmap.PixelHeight})"));
    }

    private static RenderTargetBitmap RenderIcon(int size, bool plated = true)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            DrawIcon(dc, new Rect(0, 0, size, size), plated);
        }

        return Rasterise(visual, size, size);
    }

    private static RenderTargetBitmap RenderWide(int width, int height)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var side = height * 0.6;
            DrawIcon(dc, new Rect((width - side) / 2, (height - side) / 2, side, side), plated: true);
        }

        return Rasterise(visual, width, height);
    }

    private static void DrawIcon(DrawingContext dc, Rect bounds, bool plated)
    {
        double X(double u) => bounds.X + (u * bounds.Width);
        double Y(double v) => bounds.Y + (v * bounds.Height);
        double S(double u) => u * bounds.Width;

        if (plated)
        {
            // Navy tile with one muted blue sphere in the top right, like the spheres on the website and README art.
            var radius = bounds.Width * 0.22;
            var tileShape = new RectangleGeometry(bounds, radius, radius);
            tileShape.Freeze();
            var tile = new LinearGradientBrush(NavyLight, Navy, new Point(0, 0), new Point(1, 1));
            tile.Freeze();
            dc.DrawGeometry(tile, null, tileShape);

            if (bounds.Width >= 40)
            {
                var sphere = new RadialGradientBrush(BlueLight, Blue) { GradientOrigin = new Point(0.3, 0.3), Center = new Point(0.4, 0.4) };
                sphere.Freeze();
                dc.PushClip(tileShape);
                dc.DrawEllipse(sphere, null, new Point(X(0.90), Y(0.08)), S(0.36), S(0.36));
                dc.Pop();
            }
        }

        // On a transparent (unplated) background the page is blue so it stays visible on light and dark taskbars.
        var page = Solid(plated ? Paper : Blue);
        var fold = Solid(plated ? Line : Navy);
        var lines = Solid(plated ? Color.FromArgb(0x73, Muted.R, Muted.G, Muted.B) : Color.FromArgb(0xC0, Paper.R, Paper.G, Paper.B));
        var lens = Solid(plated ? Paper : Mist);

        // Page with a folded corner.
        var pageGeometry = Geometry(
            (X(0.20), Y(0.14)), (X(0.56), Y(0.14)), (X(0.70), Y(0.28)), (X(0.70), Y(0.86)), (X(0.20), Y(0.86)));
        dc.DrawGeometry(page, null, pageGeometry);
        dc.DrawGeometry(fold, null, Geometry((X(0.56), Y(0.14)), (X(0.70), Y(0.28)), (X(0.56), Y(0.28))));

        // Text lines; the third is highlighted in mist blue, as a found match.
        var lineHeight = S(0.045);
        double[] widths = [0.36, 0.28, 0.34, 0.22, 0.30];
        for (var i = 0; i < widths.Length; i++)
        {
            var top = Y(0.33 + (i * 0.09));
            if (i == 2)
            {
                dc.DrawRoundedRectangle(Solid(Mist), null, new Rect(X(0.25) - S(0.02), top - S(0.018), S(widths[i]) + S(0.04), lineHeight + S(0.036)), S(0.02), S(0.02));
            }

            dc.DrawRoundedRectangle(i == 2 ? Solid(plated ? Ink : Navy) : lines, null, new Rect(X(0.25), top, S(widths[i]), lineHeight), lineHeight / 2, lineHeight / 2);
        }

        // Magnifying lens over the lower right of the page. On the tile, a navy outline separates the paper-coloured
        // lens from the paper page, so it stays readable down to 16 pixels.
        var centre = new Point(X(0.66), Y(0.63));
        var lensRadius = S(0.14);
        var handleStart = new Point(X(0.765), Y(0.735));
        var handleEnd = new Point(X(0.86), Y(0.83));
        if (plated)
        {
            var outline = new Pen(Solid(Navy), S(0.065 + 0.06));
            outline.Freeze();
            var handleOutline = new Pen(Solid(Navy), S(0.09 + 0.06)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            handleOutline.Freeze();
            dc.DrawLine(handleOutline, handleStart, handleEnd);
            dc.DrawEllipse(null, outline, centre, lensRadius, lensRadius);
        }

        var glass = new RadialGradientBrush(Color.FromArgb(0x70, Mist.R, Mist.G, Mist.B), Color.FromArgb(0x50, Blue.R, Blue.G, Blue.B))
        {
            GradientOrigin = new Point(0.3, 0.3),
        };
        glass.Freeze();
        var ring = new Pen(lens, S(0.065));
        ring.Freeze();
        var handle = new Pen(lens, S(0.09)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        handle.Freeze();
        dc.DrawLine(handle, handleStart, handleEnd);
        dc.DrawEllipse(glass, ring, centre, lensRadius, lensRadius);
    }

    private static SolidColorBrush Solid(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static StreamGeometry Geometry(params (double X, double Y)[] points)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(points[0].X, points[0].Y), isFilled: true, isClosed: true);
            for (var i = 1; i < points.Length; i++)
            {
                context.LineTo(new Point(points[i].X, points[i].Y), isStroked: false, isSmoothJoin: false);
            }
        }

        geometry.Freeze();
        return geometry;
    }

    private static RenderTargetBitmap Rasterise(Visual visual, int width, int height)
    {
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] Encode(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static void Save(BitmapSource bitmap, string path)
    {
        File.WriteAllBytes(path, Encode(bitmap));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {Path.GetFileName(path)} ({bitmap.PixelWidth}x{bitmap.PixelHeight})"));
    }

    /// <summary>Writes an ICO file whose images are stored as PNG (supported since Windows Vista).</summary>
    private static void WriteIco(string path, int[] sizes)
    {
        var images = sizes.Select(s => Encode(RenderIcon(s))).ToArray();
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)sizes.Length);

        var offset = 6 + (16 * sizes.Length);
        for (var i = 0; i < sizes.Length; i++)
        {
            writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
            writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(images[i].Length);
            writer.Write(offset);
            offset += images[i].Length;
        }

        foreach (var image in images)
        {
            writer.Write(image);
        }

        Console.WriteLine($"  {Path.GetFileName(path)} ({string.Join(", ", sizes)})");
    }
}
