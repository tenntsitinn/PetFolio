using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Microsoft.Win32;

// Codex 26.1120 activity material: #ffffffe6 / #202020e6,
// border token at 60%, with white inset highlights. Layout stays in BubbleLayout.
static class BubbleAppearance
{
    // Native Status Bubble --text-primary / --text-secondary tokens.
    // Solid RGB colours: Default text never inherits panel or pet-text alpha.
    static readonly Color lightText = ColorTranslator.FromHtml("#0D0D0D");
    static readonly Color darkText = ColorTranslator.FromHtml("#FFFFFF");
    static readonly Color lightSecondary = ColorTranslator.FromHtml("#5D5D5D");
    static readonly Color darkSecondary = ColorTranslator.FromHtml("#CDCDCD");
    internal static bool? ReadSystemDark()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return key != null && Convert.ToInt32(key.GetValue("AppsUseLightTheme", 1)) == 0;
        }
        catch (System.Security.SecurityException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        catch (System.IO.IOException)
        {
            return null;
        }
    }

    internal static Color Surface(bool dark)
    {
        return dark ? Color.FromArgb(230, 32, 32, 32) : Color.FromArgb(230, 255, 255, 255);
    }

    internal static Color Text(bool dark)
    {
        return dark ? darkText : lightText;
    }

    internal static Color Secondary(bool dark)
    {
        return dark ? darkSecondary : lightSecondary;
    }

    internal static Color Border(bool dark)
    {
        return Color.FromArgb(dark ? 23 : 16, dark ? Color.White : Color.Black);
    }

    // Cache by physical size and theme. Moving a bubble reuses its edge pixels.
    static readonly System.Collections.Generic.Dictionary<string, Bitmap> edges =
        new System.Collections.Generic.Dictionary<string, Bitmap>();

    internal static void DrawEdge(Graphics g, GraphicsPath shape, RectangleF bounds, bool dark)
    {
        float scale;
        using (var transform = g.Transform)
            scale = transform.Elements[0];
        int width = Math.Max(1, (int)Math.Round(bounds.Width * scale));
        int height = Math.Max(1, (int)Math.Round(bounds.Height * scale));
        float radius = Math.Min(BubbleLayout.Radius, Math.Min(bounds.Width, bounds.Height) / 2);
        string key = width + ":" + height + ":" + dark + ":" + bounds.Width + ":" + bounds.Height;
        Bitmap edge;
        if (!edges.TryGetValue(key, out edge))
        {
            // A bounded cache also handles repeated monitor/DPI changes.
            if (edges.Count >= 16)
            {
                foreach (var old in edges.Values) old.Dispose();
                edges.Clear();
            }
            edge = EdgeFrame(width, height, bounds.Width, bounds.Height, radius, dark);
            edges.Add(key, edge);
        }
        var state = g.Save();
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(edge, bounds, new RectangleF(0, 0, width, height), GraphicsUnit.Pixel);
        g.Restore(state);
    }

    internal static Bitmap EdgeFrame(int width, int height, float logicalWidth, float logicalHeight, float radius, bool dark)
    {
        var bitmap = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        var pixels = new byte[width * height * 4];
        // Integrate coverage within each physical pixel, rather than clipping a
        // thick GDI pen against a second, independently rasterized outline.
        const int samples = 4;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                double alpha = 0, rgb = 0;
                for (int sy = 0; sy < samples; sy++)
                    for (int sx = 0; sx < samples; sx++)
                    {
                        double px = (x + (sx + .5) / samples) * logicalWidth / width;
                        double py = (y + (sy + .5) / samples) * logicalHeight / height;
                        double d = Distance(px, py, logicalWidth, logicalHeight, radius);
                        if (d > 0) continue;
                        // CSS inset 0 1px 1px and inset 0 -1px 2px.
                        // Gaussian half-plane coverage of each shifted inner edge.
                        double top = GaussianCoverage(Distance(px, py - 1, logicalWidth, logicalHeight, radius) / .5) * (dark ? .2 : .6);
                        double bottom = GaussianCoverage(Distance(px, py + 1, logicalWidth, logicalHeight, radius)) * (dark ? 20.0 / 255 : .2);
                        double highlight = top + bottom * (1 - top);
                        double border = d >= -1 ? Border(dark).A / 255.0 : 0;
                        double a = border + highlight * (1 - border);
                        double c = (dark ? border : 0) + highlight * (1 - border);
                        alpha += a;
                        rgb += c;
                    }
                int offset = (y * width + x) * 4;
                pixels[offset] = pixels[offset + 1] = pixels[offset + 2] = (byte)Math.Round(rgb * 255 / (samples * samples));
                pixels[offset + 3] = (byte)Math.Round(alpha * 255 / (samples * samples));
            }
        var data = bitmap.LockBits(new Rectangle(0, 0, width, height), System.Drawing.Imaging.ImageLockMode.WriteOnly,
            System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try { System.Runtime.InteropServices.Marshal.Copy(pixels, 0, data.Scan0, pixels.Length); }
        finally { bitmap.UnlockBits(data); }
        return bitmap;
    }

    static double Distance(double x, double y, double width, double height, double radius)
    {
        double dx = Math.Abs(x - width / 2) - (width / 2 - radius);
        double dy = Math.Abs(y - height / 2) - (height / 2 - radius);
        return Math.Sqrt(Math.Max(0, dx) * Math.Max(0, dx) + Math.Max(0, dy) * Math.Max(0, dy)) + Math.Min(Math.Max(dx, dy), 0) - radius;
    }

    static double GaussianCoverage(double distance)
    {
        // Normal CDF approximation; sufficiently accurate below an 8-bit alpha step.
        double x = Math.Abs(distance);
        double t = 1 / (1 + .2316419 * x);
        double tail = .3989422804 * Math.Exp(-x * x / 2) * t *
            (.319381530 + t * (-.356563782 + t * (1.781477937 + t * (-1.821255978 + t * 1.330274429))));
        return distance >= 0 ? 1 - tail : tail;
    }
}
