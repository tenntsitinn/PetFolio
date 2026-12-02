using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// A small, non-activating popup; quota polling remains owned by QuotaService.
sealed class QuotaResetTip : Form
{
    string caption = "";
    float scale = 1;
    Color borderColor = Color.FromArgb(61, 61, 61);
    Color textColor = Color.FromArgb(241, 241, 241);

    internal QuotaResetTip()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(44, 44, 44);
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x08000080; return p; }
    }

    internal static string Caption(string period, long? reset, DateTime utcNow)
    {
        if (!reset.HasValue) return period + " · Reset time unavailable";
        double seconds = reset.Value - (utcNow.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        if (seconds <= 0) return period + " · Reset pending";
        double minutes = Math.Ceiling(seconds / 60);
        string duration = minutes >= 1440 ? Math.Floor(minutes / 1440) + "d " + Math.Floor(minutes % 1440 / 60) + "h" :
            minutes >= 60 ? Math.Floor(minutes / 60) + "h " + (minutes % 60) + "m" : minutes + "m";
        return period + " · Resets in " + duration;
    }

    internal static int Hit(PointF point, bool first, bool second)
    {
        if (!first && !second) return 0;
        bool single = first != second;
        // Each metric is one hover target: period, percentage and progress bar.
        // Keep the title, footer and the gap between columns outside the target.
        float width = single ? 192 : 98;
        if (first && new RectangleF(8, 29, width, 49).Contains(point)) return 1;
        if (second && new RectangleF(single ? 8 : 110, 29, width, 49).Contains(point)) return 2;
        return 0;
    }

    internal static readonly Color DarkSurface = Color.FromArgb(45, 45, 45);
    internal static readonly Color LightSurface = Color.FromArgb(26, 28, 31);

    internal void Present(Form owner, string text, Rectangle anchor, float dpiScale, Color surface, Color border)
    {
        Color ink = Color.White;
        if (BackColor != surface || borderColor != border || textColor != ink)
        {
            BackColor = surface;
            borderColor = border;
            textColor = ink;
            Invalidate();
        }
        if (caption != text || scale != dpiScale || !Visible)
        {
            caption = text;
            scale = dpiScale;
            using (var font = new Font("Segoe UI", 11 * scale, GraphicsUnit.Pixel))
                Size = new Size(TextRenderer.MeasureText(caption, font, Size.Empty, TextFormatFlags.NoPadding).Width + (int)(24 * scale), (int)(30 * scale));
            using (var path = Shape(new RectangleF(0, 0, Width, Height), 14 * scale))
            {
                var previous = Region;
                Region = new Region(path);
                if (previous != null) previous.Dispose();
            }
            Invalidate();
        }
        var area = Screen.FromRectangle(anchor).WorkingArea;
        int y = anchor.Top - Height - (int)(6 * scale);
        if (y < area.Top) y = anchor.Bottom + (int)(6 * scale);
        Location = new Point(Math.Max(area.Left, Math.Min(anchor.Left, area.Right - Width)), Math.Max(area.Top, Math.Min(y, area.Bottom - Height)));
        if (!Visible) Show(owner);
    }

    static GraphicsPath Shape(RectangleF r, float radius)
    {
        float d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Shape(new RectangleF(.5f, .5f, Width - 1, Height - 1), 14 * scale))
        using (var border = new Pen(borderColor)) e.Graphics.DrawPath(border, path);
        using (var font = new Font("Segoe UI", 11 * scale, GraphicsUnit.Pixel))
            TextRenderer.DrawText(e.Graphics, caption, font, ClientRectangle, textColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }
}
