using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

/// <summary>What a button in the drawing toolbar does.</summary>
internal enum DrawingTool
{
    Mouse,
    Pen,
    Arrow,
    Text,
    Color,
    Undo,
    Clear,
    Done
}

/// <summary>The toolbar for Quick Draw. It looks like a stretched app icon and doesn't appear in recordings.</summary>
internal sealed class DrawingBar : Form
{
    private struct Item
    {
        public DrawingTool Tool;
        public Color Color;
        public Rectangle Bounds;
    }

    // Black, red, blue, green, yellow
    private static readonly Color[] Colors = { Color.Black, RecordIcon.Red, Color.FromArgb(0, 120, 215), Color.FromArgb(0, 158, 73), Color.FromArgb(255, 196, 0) };

    private readonly int height = Theme.Px(56);
    private readonly int shadow = Theme.Px(6);
    private readonly Font font = Theme.TextFont(10.5f, false);
    private readonly Item[] items;
    private readonly int width;
    private int hovered = -1;
    private int pressed = -1;
    private bool dragging;
    private Point pressedAt;
    private Point startLocation;

    internal event Action<DrawingTool> Chosen;

    internal DrawingTool Tool { get; private set; }
    internal Color PenColor { get; private set; }

    /// <summary>Without a drawing there is nothing to undo.</summary>
    internal bool HasDrawing
    {
        set
        {
            if (hasDrawing == value) return;
            hasDrawing = value;
            Render();
        }
    }

    private bool hasDrawing;

    internal DrawingBar(Rectangle workingArea)
    {
        Tool = DrawingTool.Pen;
        PenColor = RecordIcon.Red;
        items = new Item[7 + Colors.Length];
        int x = Theme.Px(14), index = 0;
        foreach (DrawingTool tool in new[] { DrawingTool.Mouse, DrawingTool.Pen, DrawingTool.Arrow, DrawingTool.Text }) Add(ref index, ref x, tool, Color.Empty, 46);
        x += Theme.Px(10);
        foreach (Color color in Colors) Add(ref index, ref x, DrawingTool.Color, color, 30);
        x += Theme.Px(10);
        foreach (DrawingTool tool in new[] { DrawingTool.Undo, DrawingTool.Clear, DrawingTool.Done }) Add(ref index, ref x, tool, Color.Empty, 46);
        width = x + Theme.Px(14);

        Text = "Quick Draw tools";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        Bounds = new Rectangle(workingArea.Left + (workingArea.Width - width) / 2 - shadow, workingArea.Top + Theme.Px(10), width + 2 * shadow, height + 2 * shadow);
    }

    private void Add(ref int index, ref int x, DrawingTool tool, Color color, int itemWidth)
    {
        items[index++] = new Item { Tool = tool, Color = color, Bounds = new Rectangle(shadow + x, shadow, Theme.Px(itemWidth), height) };
        x += Theme.Px(itemWidth);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= Native.WsExLayered | Native.WsExNoActivate | Native.WsExToolWindow;
            return parameters;
        }
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override void OnHandleCreated(EventArgs args)
    {
        base.OnHandleCreated(args);
        Native.ExcludeFromCapture(Handle);
        Render();
    }

    private void Render()
    {
        if (!IsHandleCreated) return;
        using (Bitmap image = Draw()) Native.SetLayeredImage(Handle, image, Location);
        UpdateBounds();
    }

    internal Bitmap Draw()
    {
        var image = new Bitmap(width + 2 * shadow, height + 2 * shadow, PixelFormat.Format32bppPArgb);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            Theme.DrawShape(graphics, new RectangleF(shadow, shadow, width, height), height / 2f, shadow, RecordIcon.Stroke(height));
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            for (int i = 0; i < items.Length; i++) DrawItem(graphics, items[i], i == hovered);
        }
        return image;
    }

    private void DrawItem(Graphics graphics, Item item, bool hover)
    {
        bool enabled = hasDrawing || item.Tool != DrawingTool.Undo && item.Tool != DrawingTool.Clear;
        var center = new PointF(item.Bounds.X + item.Bounds.Width / 2f, item.Bounds.Y + item.Bounds.Height / 2f);
        if (item.Tool == DrawingTool.Color)
        {
            float radius = Theme.Px(9);
            using (var brush = new SolidBrush(item.Color)) graphics.FillEllipse(brush, center.X - radius, center.Y - radius, 2 * radius, 2 * radius);
            if (item.Color != PenColor && !hover) return;
            radius += Theme.Px(3.5f);
            using (var pen = new Pen(item.Color == PenColor ? Theme.Gray : Theme.Line, Theme.Px(2))) graphics.DrawEllipse(pen, center.X - radius, center.Y - radius, 2 * radius, 2 * radius);
            return;
        }

        if (item.Tool == Tool || hover && enabled)
            using (var brush = new SolidBrush(item.Tool == Tool ? Theme.Hover : Theme.Light))
            using (GraphicsPath path = Theme.Rounded(new RectangleF(item.Bounds.X + Theme.Px(1), item.Bounds.Y + Theme.Px(5), item.Bounds.Width - Theme.Px(2), item.Bounds.Height - Theme.Px(10)), Theme.Px(10)))
                graphics.FillPath(brush, path);

        Color color = enabled ? Theme.Gray : Color.FromArgb(190, 190, 190);
        GraphicsState saved = graphics.Save();
        graphics.TranslateTransform(center.X, item.Bounds.Y + Theme.Px(20));
        graphics.ScaleTransform(height / 56f, height / 56f);
        using (var pen = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        using (var brush = new SolidBrush(color)) DrawSymbol(graphics, pen, brush, item.Tool);
        graphics.Restore(saved);

        using (var brush = new SolidBrush(color))
        using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            graphics.DrawString(item.Tool.ToString(), font, brush, new RectangleF(item.Bounds.X, item.Bounds.Y + Theme.Px(31), item.Bounds.Width, Theme.Px(16)), format);
    }

    /// <summary>Drawn in units of 1 pixel at 100 % scaling, around the origin.</summary>
    private static void DrawSymbol(Graphics graphics, Pen pen, Brush brush, DrawingTool tool)
    {
        switch (tool)
        {
            case DrawingTool.Mouse:
                graphics.DrawPolygon(pen, new[] { new PointF(-5, -8), new PointF(-5, 6), new PointF(-1.5f, 2.8f), new PointF(1, 8), new PointF(3.6f, 6.8f), new PointF(1.2f, 1.8f), new PointF(6, 1.6f) });
                break;
            case DrawingTool.Pen:
                graphics.DrawPolygon(pen, new[] { new PointF(-7, 8), new PointF(-5.6f, 2.4f), new PointF(4, -7.2f), new PointF(8, -3.2f), new PointF(-1.6f, 6.4f) });
                graphics.DrawLine(pen, 1.4f, -4.6f, 5.4f, -0.6f);
                break;
            case DrawingTool.Arrow:
                graphics.DrawLine(pen, -7, 7, 7, -7);
                graphics.DrawLines(pen, new[] { new PointF(-1.5f, -7), new PointF(7, -7), new PointF(7, 1.5f) });
                break;
            case DrawingTool.Text:
                graphics.DrawLines(pen, new[] { new PointF(-7, -4.5f), new PointF(-7, -7.5f), new PointF(7, -7.5f), new PointF(7, -4.5f) });
                graphics.DrawLine(pen, 0, -7.5f, 0, 7.5f);
                graphics.DrawLine(pen, -2.8f, 7.5f, 2.8f, 7.5f);
                break;
            case DrawingTool.Undo:
                graphics.DrawArc(pen, -6, -4, 12, 11, 270, 180);
                graphics.DrawLine(pen, 0, -4, -7, -4);
                graphics.DrawLine(pen, 0, 7, -4, 7);
                graphics.DrawLines(pen, new[] { new PointF(-3.5f, -7.5f), new PointF(-7, -4), new PointF(-3.5f, -0.5f) });
                break;
            case DrawingTool.Clear:
                graphics.DrawLine(pen, -7, -5, 7, -5);
                graphics.DrawLines(pen, new[] { new PointF(-2.5f, -5), new PointF(-2.5f, -8), new PointF(2.5f, -8), new PointF(2.5f, -5) });
                graphics.DrawLines(pen, new[] { new PointF(-5.2f, -5), new PointF(-4.2f, 8), new PointF(4.2f, 8), new PointF(5.2f, -5) });
                break;
            case DrawingTool.Done:
                graphics.FillEllipse(brush, -9, -9, 18, 18);
                using (var check = new Pen(Color.White, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    graphics.DrawLines(check, new[] { new PointF(-4, 0.3f), new PointF(-1.2f, 3.2f), new PointF(4.2f, -3) });
                break;
        }
    }

    // ---- Mouse ----

    private int ItemAt(Point point)
    {
        return Array.FindIndex(items, item => item.Bounds.Contains(point));
    }

    protected override void OnMouseDown(MouseEventArgs args)
    {
        if (args.Button != MouseButtons.Left) return;
        pressed = ItemAt(args.Location);
        dragging = pressed < 0;
        pressedAt = Cursor.Position;
        startLocation = Location;
    }

    protected override void OnMouseMove(MouseEventArgs args)
    {
        if (dragging)
        {
            Location = new Point(startLocation.X + Cursor.Position.X - pressedAt.X, startLocation.Y + Cursor.Position.Y - pressedAt.Y);
            return;
        }
        int item = ItemAt(args.Location);
        Cursor = item >= 0 ? Cursors.Hand : Cursors.SizeAll;
        if (item == hovered) return;
        hovered = item;
        Render();
    }

    protected override void OnMouseLeave(EventArgs args)
    {
        base.OnMouseLeave(args);
        hovered = -1;
        Render();
    }

    protected override void OnMouseUp(MouseEventArgs args)
    {
        dragging = false;
        int item = ItemAt(args.Location);
        bool clicked = item >= 0 && item == pressed;
        pressed = -1;
        if (!clicked) return;
        DrawingTool tool = items[item].Tool;
        if (tool == DrawingTool.Color)
        {
            PenColor = items[item].Color;
            // Choosing a color means drawing with it.
            if (Tool == DrawingTool.Mouse) Tool = DrawingTool.Pen;
        }
        else if (tool <= DrawingTool.Text)
        {
            Tool = tool;
        }
        Render();
        if (Chosen != null) Chosen(tool);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) font.Dispose();
        base.Dispose(disposing);
    }
}
