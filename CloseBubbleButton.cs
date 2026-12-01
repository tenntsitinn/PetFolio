using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A small owned, nonactivating window lets the button protrude beyond the bubble
// without resizing its content, glass mask, drag geometry or shadow.
sealed class CloseBubbleButton : Form
{
    internal const int Diameter = 20, OffsetX = -4, OffsetY = -5;
    readonly Action dismiss;
    readonly ToolTip tooltip = new ToolTip();
    Color colour, ink;
    bool nativeAppearance, dark;
    float scale = 1f;
    bool pressed;
    internal CloseBubbleButton(Action handler)
    {
        dismiss = handler;
        Text = "Hide bubble";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(Diameter, Diameter);
        Cursor = Cursors.Hand;
        AccessibleName = "Hide bubble";
        AccessibleRole = AccessibleRole.PushButton;
        tooltip.SetToolTip(this, "Hide bubble");
    }

    protected override bool ShowWithoutActivation
    {
        get
        {
            return true;
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x80 | 0x80000;
            return p;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21)
        {
            m.Result = new IntPtr(3);
            return;
        }

        base.WndProc(ref m);
    }

    internal void SetColours(Color value, Color text, bool native = false, bool isDark = false)
    {
        if (colour == value && ink == text && nativeAppearance == native && dark == isDark)
            return;
        colour = value;
        ink = text;
        nativeAppearance = native;
        dark = isDark;
        if (IsHandleCreated)
            Render();
    }

    internal void SetScale(float value)
    {
        scale = value;
        ClientSize = new Size((int)Math.Round(Diameter * scale), (int)Math.Round(Diameter * scale));
        if (IsHandleCreated) Render();
    }

    internal void Follow(Point bubble, bool visible)
    {
        if (!visible)
        {
            pressed = false;
            Capture = false;
            if (Visible)
                Native.HidePreservingOrder(this);
            return;
        }

        var position = new Point(bubble.X + (int)Math.Round(OffsetX * scale), bubble.Y + (int)Math.Round(OffsetY * scale));
        if (Location != position || !Visible)
            Native.SetWindowPos(Handle, IntPtr.Zero, position.X, position.Y, 0, 0, 0x0010 | 0x0001 | 0x0004);
        if (!Visible)
            Native.ShowPreservingOrder(this);
        KeepAboveBubble();
    }

    void KeepAboveBubble()
    {
        if (Owner == null || !Owner.IsHandleCreated || !Visible)
            return;
        // Restore our place immediately above the content, not at the top of
        // the desktop: unrelated menus must still be able to cover both.
        IntPtr above = Native.GetWindow(Owner.Handle, 3); // GW_HWNDPREV
        if (above == Handle)
            return;
        Native.SetWindowPos(Handle, above, 0, 0, 0, 0,
            0x0010 | 0x0001 | 0x0002 | 0x0200); // no activation or owner reordering
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && Inside(new Point((int)(e.X / scale), (int)(e.Y / scale))))
        {
            pressed = true;
            Capture = true;
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left)
            return;
        bool click = pressed && Inside(new Point((int)(e.X / scale), (int)(e.Y / scale)));
        pressed = false;
        Capture = false;
        if (click)
            dismiss();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture)
            pressed = false;
    }

    static bool Inside(Point p)
    {
        double x = p.X - 10, y = p.Y - 10;
        return x * x + y * y <= 100;
    }

    internal static bool Hovered(Point pointer, Rectangle bubble, bool buttonVisible)
    {
        if (bubble.Contains(pointer))
        {
            double radius = Math.Min(BubbleLayout.Radius * bubble.Width / (double)BubbleLayout.Width, Math.Min(bubble.Width, bubble.Height) / 2.0);
            double dx = Math.Max(0, Math.Abs(pointer.X - bubble.Left - bubble.Width / 2.0) - (bubble.Width / 2.0 - radius));
            double dy = Math.Max(0, Math.Abs(pointer.Y - bubble.Top - bubble.Height / 2.0) - (bubble.Height / 2.0 - radius));
            if (dx * dx + dy * dy <= radius * radius)
                return true;
        }

        // The protruding button is part of the hover region once revealed.
        double factor = bubble.Width / (double)BubbleLayout.Width;
        return buttonVisible && Inside(new Point((int)((pointer.X - bubble.X) / factor) - OffsetX, (int)((pointer.Y - bubble.Y) / factor) - OffsetY));
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Render();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Render();
    }

    internal static Bitmap Frame(Color fill, Color text, bool native = false, bool dark = false, float scale = 1f)
    {
        int pixels = (int)Math.Round(Diameter * scale);
        var frame = new Bitmap(pixels, pixels, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(frame))
        {
            g.Clear(Color.Transparent);
            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var brush = new SolidBrush(fill))
                g.FillEllipse(brush, 0, 0, Diameter, Diameter);
            if (native)
                using (var shape = new GraphicsPath())
                {
                    shape.AddEllipse(.5f, .5f, Diameter - 1, Diameter - 1);
                    BubbleAppearance.DrawEdge(g, shape, new RectangleF(0, 0, Diameter, Diameter), dark);
                }
            else
                using (var outline = new Pen(PetTheme.Outline(fill), 1f))
                    g.DrawEllipse(outline, .5f, .5f, Diameter - 1, Diameter - 1);
            // Compact, round-ended cross matching the native close affordance.
            using (var pen = new Pen(text, 2f))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLine(pen, 7f, 7f, 13f, 13f);
                g.DrawLine(pen, 13f, 7f, 7f, 13f);
            }
        }

        return frame;
    }

    void Render()
    {
        if (!IsHandleCreated || IsDisposed)
            return;
        using (var bitmap = Frame(colour, ink, nativeAppearance, dark, scale))
        {
            var screen = Native.GetDC(IntPtr.Zero);
            var dc = Native.CreateCompatibleDC(screen);
            IntPtr h = bitmap.GetHbitmap(Color.FromArgb(0));
            var previous = Native.SelectObject(dc, h);
            try
            {
                var pos = new Native.POINT
                {
                    X = Left,
                    Y = Top
                };
                var origin = new Native.POINT();
                var size = new Native.SIZE
                {
                    Width = bitmap.Width,
                    Height = bitmap.Height
                };
                var blend = new Native.BLEND
                {
                    SourceConstantAlpha = 255,
                    AlphaFormat = 1
                };
                if (!Native.UpdateLayeredWindow(Handle, screen, ref pos, ref size, dc, ref origin, 0, ref blend, 2))
                    Program.Record("close-button-render-error", new { error = Marshal.GetLastWin32Error() });
            }
            finally
            {
                Native.SelectObject(dc, previous);
                Native.DeleteObject(h);
                Native.DeleteDC(dc);
                Native.ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            tooltip.Dispose();
        base.Dispose(disposing);
    }
}
