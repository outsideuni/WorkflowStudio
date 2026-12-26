using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

/// <summary>Colors, sizes and controls of all windows. They follow the app icon: white, grey and red while recording.</summary>
internal static class Theme
{
    internal static readonly Color Gray = RecordIcon.Gray;
    internal static readonly Color Light = Color.FromArgb(241, 241, 241);
    internal static readonly Color Hover = Color.FromArgb(228, 228, 228);
    internal static readonly Color Line = Color.FromArgb(200, 200, 200);

    private static readonly float Scale = ScreenScale();

    /// <summary>Converts a size at 100 % scaling to pixels.</summary>
    internal static int Px(float value)
    {
        return (int)Math.Round(value * Scale);
    }

    internal static Font TextFont(float size, bool strong)
    {
        return new Font(strong ? "Segoe UI Semibold" : "Segoe UI", size * Scale, GraphicsUnit.Pixel);
    }

    internal static GraphicsPath Rounded(RectangleF bounds, float radius)
    {
        float diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>A white shape with the grey ring of the icon and a soft shadow. The image is larger than the shape by the shadow on each side.</summary>
    internal static void DrawShape(Graphics graphics, RectangleF shape, float radius, int shadow, float stroke)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        for (int ring = shadow; ring > 0; ring--)
            using (var brush = new SolidBrush(Color.FromArgb(9, 0, 0, 0)))
            using (GraphicsPath path = Rounded(new RectangleF(shape.X - ring, shape.Y - ring + 1, shape.Width + 2 * ring, shape.Height + 2 * ring - 1), radius + ring))
                graphics.FillPath(brush, path);
        using (GraphicsPath path = Rounded(RectangleF.Inflate(shape, -stroke / 2, -stroke / 2), radius - stroke / 2))
        using (var white = new SolidBrush(Color.White))
        using (var pen = new Pen(Gray, stroke))
        {
            graphics.FillPath(white, path);
            graphics.DrawPath(pen, path);
        }
    }

    private static float ScreenScale()
    {
        using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero)) return screen.DpiX / 96f;
    }
}

/// <summary>A flat button with rounded corners.</summary>
internal sealed class FlatButton : Button
{
    private Color fill = Theme.Light;
    private bool hovered;
    private bool pressed;

    /// <summary>Shows a small arrow for a drop-down menu.</summary>
    internal bool Arrow;

    /// <summary>Background color. The text is white on dark colors.</summary>
    internal Color Fill
    {
        get { return fill; }
        set
        {
            fill = value;
            Invalidate();
        }
    }

    internal FlatButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs args) { hovered = true; Invalidate(); base.OnMouseEnter(args); }
    protected override void OnMouseLeave(EventArgs args) { hovered = false; Invalidate(); base.OnMouseLeave(args); }
    protected override void OnMouseDown(MouseEventArgs args) { pressed = true; Invalidate(); base.OnMouseDown(args); }
    protected override void OnMouseUp(MouseEventArgs args) { pressed = false; Invalidate(); base.OnMouseUp(args); }

    protected override void OnPaint(PaintEventArgs args)
    {
        Graphics graphics = args.Graphics;
        graphics.Clear(Parent == null ? Color.White : Parent.BackColor);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        bool dark = fill.GetBrightness() < 0.6f;
        Color color = fill;
        if (hovered && Enabled) color = dark ? ControlPaint.Light(fill, 0.15f) : Theme.Hover;
        if (pressed && Enabled) color = dark ? ControlPaint.Dark(fill, 0.02f) : Theme.Line;
        if (!Enabled) color = Theme.Light;
        float radius = Theme.Px(8);
        using (var brush = new SolidBrush(color))
        using (GraphicsPath path = Theme.Rounded(ClientRectangle, radius)) graphics.FillPath(brush, path);
        if (Focused && ShowFocusCues)
            using (var pen = new Pen(Theme.Gray, Theme.Px(2)))
            using (GraphicsPath path = Theme.Rounded(RectangleF.Inflate(ClientRectangle, -Theme.Px(1), -Theme.Px(1)), radius - 1)) graphics.DrawPath(pen, path);

        Color text = !Enabled ? Color.FromArgb(150, 150, 150) : dark ? Color.White : Theme.Gray;
        Rectangle area = ClientRectangle;
        if (Arrow)
        {
            int size = Theme.Px(4), x = area.Right - Theme.Px(15), y = area.Height / 2 - size / 2;
            using (var pen = new Pen(text, Theme.Px(1.5f))) graphics.DrawLines(pen, new[] { new Point(x - size, y), new Point(x, y + size), new Point(x + size, y) });
            area = Rectangle.FromLTRB(area.Left + Theme.Px(10), area.Top, x - size - Theme.Px(2), area.Bottom);
        }
        TextRenderer.DrawText(graphics, Text, Font, area, text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding
            | (Arrow ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) | (ShowKeyboardCues ? 0 : TextFormatFlags.HidePrefix));
    }
}

/// <summary>A check box in the colors of the icon.</summary>
internal sealed class FlatCheckBox : CheckBox
{
    internal FlatCheckBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs args)
    {
        Graphics graphics = args.Graphics;
        graphics.Clear(Parent == null ? Color.White : Parent.BackColor);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        Color color = Enabled ? Theme.Gray : Theme.Line;
        int side = Theme.Px(16);
        var box = new RectangleF(1, (Height - side) / 2f, side, side);
        using (GraphicsPath path = Theme.Rounded(box, Theme.Px(4)))
        using (var brush = new SolidBrush(Checked ? color : Color.White))
        using (var pen = new Pen(color, Theme.Px(1.5f)))
        {
            graphics.FillPath(brush, path);
            graphics.DrawPath(pen, path);
        }
        if (Checked)
            using (var pen = new Pen(Color.White, Theme.Px(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                graphics.DrawLines(pen, new[]
                {
                    new PointF(box.X + side * 0.24f, box.Y + side * 0.52f),
                    new PointF(box.X + side * 0.43f, box.Y + side * 0.70f),
                    new PointF(box.X + side * 0.77f, box.Y + side * 0.32f)
                });
        var area = new Rectangle(side + Theme.Px(9), 0, Width - side - Theme.Px(9), Height);
        TextRenderer.DrawText(graphics, Text, Font, area, Enabled ? Theme.Gray : Color.FromArgb(150, 150, 150), TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(graphics, area);
    }
}

/// <summary>Shows a key combination in a rounded frame.</summary>
internal sealed class KeyBox : Control
{
    private bool active;

    /// <summary>True while the box waits for new keys.</summary>
    internal bool Active
    {
        get { return active; }
        set
        {
            active = value;
            Invalidate();
        }
    }

    internal KeyBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        SetStyle(ControlStyles.Selectable, false);
    }

    protected override void OnTextChanged(EventArgs args)
    {
        base.OnTextChanged(args);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs args)
    {
        Graphics graphics = args.Graphics;
        graphics.Clear(Parent == null ? Color.White : Parent.BackColor);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float stroke = Theme.Px(active ? 2 : 1);
        using (var pen = new Pen(active ? Theme.Gray : Theme.Line, stroke))
        using (GraphicsPath path = Theme.Rounded(RectangleF.Inflate(ClientRectangle, -stroke / 2, -stroke / 2), Theme.Px(8))) graphics.DrawPath(pen, path);
        TextRenderer.DrawText(graphics, Text, Font, Rectangle.Inflate(ClientRectangle, -Theme.Px(3), 0), Theme.Gray,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}
