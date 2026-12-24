using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using DrawingColor = System.Drawing.Color;
using DrawingFont = System.Drawing.Font;
using DrawingFontStyle = System.Drawing.FontStyle;
using DrawingIcon = System.Drawing.Icon;
using DrawingLinearGradientBrush = System.Drawing.Drawing2D.LinearGradientBrush;
using DrawingPen = System.Drawing.Pen;

namespace Aion2Companion.Desktop;

/// <summary>
/// Programmatically generates crisp dark-violet glowing "A2" icons for the
/// Windows Taskbar, WPF Window chrome, and System Tray without binary .ico assets.
/// </summary>
public static class AppIconFactory
{
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);

    public static DrawingIcon CreateTrayIcon(int size = 32)
    {
        using var bmp = RenderEmblemBitmap(size);
        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = DrawingIcon.FromHandle(hIcon);
            return (DrawingIcon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    public static ImageSource CreateWpfIcon(int size = 128)
    {
        using var bmp = RenderEmblemBitmap(size);
        IntPtr hBitmap = bmp.GetHbitmap(DrawingColor.Transparent);
        try
        {
            var source = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                System.Windows.Media.Imaging.BitmapSizeOptions.FromWidthAndHeight(size, size));
            source.Freeze();
            return source;
        }
        finally
        {
            DeleteObject(hBitmap);
        }
    }

    private static Bitmap RenderEmblemBitmap(int size)
    {
        var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);

        g.Clear(DrawingColor.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        float pad = Math.Max(1f, size * 0.06f);
        float rectSize = size - pad * 2f;
        float radius = rectSize * 0.24f;
        var bounds = new RectangleF(pad, pad, rectSize, rectSize);

        using var bgPath = CreateRoundedRectPath(bounds, radius);

        // Deep abyssal dark-violet gradient background
        using (var bgBrush = new DrawingLinearGradientBrush(
            bounds,
            DrawingColor.FromArgb(255, 0x1E, 0x14, 0x42),
            DrawingColor.FromArgb(255, 0x09, 0x0B, 0x16),
            LinearGradientMode.ForwardDiagonal))
        {
            g.FillPath(bgBrush, bgPath);
        }

        // Subtle violet inner radial glow
        using (var glowPath = new GraphicsPath())
        {
            float glowSize = rectSize * 1.15f;
            glowPath.AddEllipse(
                bounds.X + rectSize * 0.1f,
                bounds.Y - rectSize * 0.25f,
                glowSize,
                glowSize);

            using var glowBrush = new PathGradientBrush(glowPath)
            {
                CenterColor = DrawingColor.FromArgb(125, 0x8B, 0x5C, 0xF6),
                SurroundColors = [DrawingColor.FromArgb(0, 0x8B, 0x5C, 0xF6)]
            };

            g.SetClip(bgPath);
            g.FillPath(glowBrush, glowPath);
            g.ResetClip();
        }

        // Outer neon-violet glowing rim
        float borderWidth = Math.Max(1.25f, size * 0.055f);
        using (var borderBrush = new DrawingLinearGradientBrush(
            bounds,
            DrawingColor.FromArgb(255, 0xC4, 0xB5, 0xFD),
            DrawingColor.FromArgb(255, 0x7C, 0x3A, 0xED),
            LinearGradientMode.ForwardDiagonal))
        using (var borderPen = new DrawingPen(borderBrush, borderWidth))
        {
            g.DrawPath(borderPen, bgPath);
        }

        // Crisp glowing "A2" typography
        float fontSize = size * 0.44f;
        using var font = new DrawingFont("Segoe UI", fontSize, DrawingFontStyle.Bold, GraphicsUnit.Pixel);
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        };

        var textRect = new RectangleF(bounds.X, bounds.Y + size * 0.02f, bounds.Width, bounds.Height);

        // Soft violet glow halo behind "A2"
        using (var haloBrush = new SolidBrush(DrawingColor.FromArgb(150, 0x8B, 0x5C, 0xF6)))
        {
            float glowOffset = Math.Max(0.75f, size * 0.028f);
            g.DrawString("A2", font, haloBrush, new RectangleF(textRect.X - glowOffset, textRect.Y, textRect.Width, textRect.Height), format);
            g.DrawString("A2", font, haloBrush, new RectangleF(textRect.X + glowOffset, textRect.Y, textRect.Width, textRect.Height), format);
            g.DrawString("A2", font, haloBrush, new RectangleF(textRect.X, textRect.Y - glowOffset, textRect.Width, textRect.Height), format);
            g.DrawString("A2", font, haloBrush, new RectangleF(textRect.X, textRect.Y + glowOffset, textRect.Width, textRect.Height), format);
        }

        // Foreground bright crystalline white-violet text
        using (var textBrush = new DrawingLinearGradientBrush(
            textRect,
            DrawingColor.FromArgb(255, 0xFF, 0xFF, 0xFF),
            DrawingColor.FromArgb(255, 0xDD, 0xD6, 0xFE),
            LinearGradientMode.Vertical))
        {
            g.DrawString("A2", font, textBrush, textRect, format);
        }

        return bmp;
    }

    private static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
    {
        float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
