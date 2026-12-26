using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

/// <summary>
/// The floating circle. A click stretches it into the panel and back, dragging moves it, right-click shows the menu.
/// This window only draws the shape, the icon and the caption. The buttons are in <see cref="Overlay"/> on top of it.
/// </summary>
internal sealed class Bubble : Form
{
    private const int OpenTime = 240;
    private const int CloseTime = 190;

    private readonly int diameter = Theme.Px(56);
    private readonly int shadow = Theme.Px(6);
    private readonly Font captionFont = Theme.TextFont(15, true);
    private readonly Timer doneTimer = new Timer { Interval = 1500 };
    private readonly Timer frameTimer = new Timer { Interval = 10 };
    private readonly Stopwatch clock = new Stopwatch();
    private IconState state = IconState.Idle;
    private string caption = "";
    private bool showDone;
    private bool pressed;
    private bool pressedIcon;
    private bool dragging;
    private Point pressedAt;
    private Point startCircle;
    private Point startPanel;

    /// <summary>The circle without its shadow, in screen coordinates.</summary>
    private Rectangle circle;
    /// <summary>The open panel. The icon is always in its upper left corner.</summary>
    private Rectangle panel;
    /// <summary>0 = circle, 1 = panel.</summary>
    private float openness;
    private float startOpenness;

    internal event Action Clicked;
    internal event Action Dragged;

    /// <summary>The animation has finished. <see cref="IsOpen"/> tells in which direction.</summary>
    internal event Action Transformed;

    internal bool IsExcludedFromCapture { get; private set; }

    /// <summary>The panel is open or about to open.</summary>
    internal bool IsOpen { get; private set; }

    internal bool IsMoving { get { return frameTimer.Enabled; } }

    /// <summary>The circle or the panel without the shadow.</summary>
    internal Rectangle Shape
    {
        get
        {
            return Rectangle.FromLTRB(Between(circle.Left, panel.Left), Between(circle.Top, panel.Top), Between(circle.Right, panel.Right), Between(circle.Bottom, panel.Bottom));
        }
    }

    /// <summary>The place of the icon, the whole circle while the panel is closed.</summary>
    private Rectangle IconArea { get { return new Rectangle(Shape.Location, circle.Size); } }

    /// <summary>Height of the row with the icon and the caption.</summary>
    internal int HeaderHeight { get { return diameter; } }

    /// <summary>Text next to the icon while the panel is open.</summary>
    internal string Caption
    {
        set
        {
            if (caption == value) return;
            caption = value;
            if (openness > 0) Render();
        }
    }

    internal Bubble()
    {
        Text = "Workflow Studio Overlay App";
        AccessibleName = "Open Workflow Studio Overlay App";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        TopMost = true;
        using (var icon = typeof(Bubble).Assembly.GetManifestResourceStream("WorkflowStudio.ico"))
            if (icon != null) Icon = new Icon(icon);

        Rectangle area = Screen.PrimaryScreen.WorkingArea;
        circle = panel = new Rectangle(area.Right - diameter - shadow - 10, area.Top + shadow + 10, diameter, diameter);
        Bounds = Rectangle.Inflate(circle, shadow, shadow);
        doneTimer.Tick += delegate
        {
            doneTimer.Stop();
            showDone = false;
            Render();
        };
        frameTimer.Tick += delegate { NextFrame(); };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            // Without activation, clicking the circle keeps the current window in the foreground.
            parameters.ExStyle |= Native.WsExLayered | Native.WsExNoActivate;
            return parameters;
        }
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    internal void SetState(IconState value)
    {
        state = value;
        Render();
    }

    /// <summary>Briefly shows a check mark when a screenshot is done.</summary>
    internal void ShowDone()
    {
        showDone = true;
        doneTimer.Stop();
        doneTimer.Start();
        Render();
    }

    // ---- Circle and panel ----

    /// <summary>Stretches the circle into a panel of this size, always to the lower right.</summary>
    internal void Open(Size size)
    {
        if (IsOpen) return;
        if (openness == 0) panel = FindPanel(size);
        Transform(true);
    }

    internal void Collapse()
    {
        if (IsOpen) Transform(false);
    }

    private void Transform(bool open)
    {
        IsOpen = open;
        AccessibleName = open ? "Close the Workflow Studio Overlay App panel" : "Open Workflow Studio Overlay App";
        // Windows users can switch animations off. Then the panel appears at once.
        if (!Native.AnimationsEnabled())
        {
            openness = open ? 1 : 0;
            Settle();
            return;
        }
        clock.Restart();
        startOpenness = openness;
        frameTimer.Start();
    }

    private void NextFrame()
    {
        float target = IsOpen ? 1 : 0;
        float progress = Math.Min(1, clock.ElapsedMilliseconds / (float)(IsOpen ? OpenTime : CloseTime));
        // Starts fast and slows down towards the end.
        openness = startOpenness + (target - startOpenness) * (1 - (float)Math.Pow(1 - progress, 3));
        if (progress >= 1)
        {
            openness = target;
            Settle();
            return;
        }
        Render();
    }

    private void Settle()
    {
        frameTimer.Stop();
        clock.Stop();
        if (!IsOpen) panel = circle;
        Render();
        if (Transformed != null) Transformed();
    }

    private Rectangle FindPanel(Size size)
    {
        Rectangle area = Screen.FromRectangle(circle).WorkingArea;
        var found = new Rectangle(circle.Location, size);
        // Near the edge of the screen the panel moves in with its icon. Closing it brings the circle back to its place.
        found.Offset(Fit(Rectangle.Inflate(found, shadow, shadow), area));
        return found;
    }

    /// <summary>The way a rectangle has to move to be inside the area.</summary>
    private static Point Fit(Rectangle bounds, Rectangle area)
    {
        return new Point(
            Math.Max(area.Left, Math.Min(bounds.Left, area.Right - bounds.Width)) - bounds.Left,
            Math.Max(area.Top, Math.Min(bounds.Top, area.Bottom - bounds.Height)) - bounds.Top);
    }

    private int Between(int closed, int open)
    {
        return (int)Math.Round(closed + (open - closed) * openness);
    }

    // ---- Drawing ----

    protected override void OnHandleCreated(EventArgs args)
    {
        base.OnHandleCreated(args);
        IsExcludedFromCapture = Native.ExcludeFromCapture(Handle);
        Render();
    }

    private void Render()
    {
        if (!IsHandleCreated) return;
        Rectangle window = Rectangle.Inflate(Shape, shadow, shadow);
        using (Bitmap image = Draw()) Native.SetLayeredImage(Handle, image, window.Location);
        // Windows creates borderless windows wider at first. The image sets the real size.
        UpdateBounds();
    }

    internal Bitmap Draw()
    {
        Rectangle shape = Shape;
        var image = new Bitmap(shape.Width + 2 * shadow, shape.Height + 2 * shadow, PixelFormat.Format32bppPArgb);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.TranslateTransform(shadow - shape.X, shadow - shape.Y);
            float stroke = RecordIcon.Stroke(diameter);
            Theme.DrawShape(graphics, shape, diameter / 2f, shadow, stroke);
            // In the corner of the panel the camera needs some distance to the ring.
            RecordIcon.DrawSymbol(graphics, RectangleF.Inflate(IconArea, -Theme.Px(6) * openness, -Theme.Px(6) * openness), showDone && state == IconState.Idle ? IconState.Done : state);
            if (openness > 0.4f && caption != "") DrawCaption(graphics, shape, (openness - 0.4f) / 0.6f);
        }
        return image;
    }

    private void DrawCaption(Graphics graphics, Rectangle shape, float opacity)
    {
        int left = shape.Left + diameter + Theme.Px(4);
        var area = new RectangleF(left, shape.Top, shape.Right - Theme.Px(20) - left, diameter);
        if (area.Width <= 0) return;
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using (var brush = new SolidBrush(Color.FromArgb((int)(255 * opacity), Theme.Gray)))
        using (var format = new StringFormat(StringFormatFlags.NoWrap) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            graphics.DrawString(caption, captionFont, brush, area, format);
    }

    // ---- Mouse ----

    protected override void OnMouseDown(MouseEventArgs args)
    {
        base.OnMouseDown(args);
        if (args.Button == MouseButtons.Right)
        {
            // Only an active window closes its menu on a click elsewhere.
            Native.SetForegroundWindow(Handle);
            return;
        }
        if (args.Button != MouseButtons.Left) return;
        pressed = true;
        dragging = false;
        pressedAt = Cursor.Position;
        pressedIcon = IconArea.Contains(pressedAt);
        startCircle = circle.Location;
        startPanel = panel.Location;
    }

    protected override void OnMouseMove(MouseEventArgs args)
    {
        base.OnMouseMove(args);
        Point position = Cursor.Position;
        Cursor = IconArea.Contains(position) ? Cursors.Hand : Cursors.SizeAll;
        if (!pressed || IsMoving) return;
        Size slop = SystemInformation.DragSize;
        if (!dragging && Math.Abs(position.X - pressedAt.X) <= slop.Width && Math.Abs(position.Y - pressedAt.Y) <= slop.Height) return;
        // Whoever moves the open panel moves the circle with it.
        if (!dragging && IsOpen) startCircle = startPanel;
        dragging = true;
        MoveTo(position.X - pressedAt.X, position.Y - pressedAt.Y);
    }

    private void MoveTo(int dx, int dy)
    {
        circle.Location = new Point(startCircle.X + dx, startCircle.Y + dy);
        panel.Location = new Point(startPanel.X + dx, startPanel.Y + dy);
        Location = new Point(Shape.X - shadow, Shape.Y - shadow);
        if (Dragged != null) Dragged();
    }

    protected override void OnMouseUp(MouseEventArgs args)
    {
        base.OnMouseUp(args);
        if (args.Button != MouseButtons.Left || !pressed) return;
        pressed = false;
        if (!dragging)
        {
            // While the panel is open, only the icon closes it.
            if (pressedIcon && Clicked != null) Clicked();
            return;
        }
        dragging = false;
        startCircle = circle.Location;
        startPanel = panel.Location;
        Point shift = Fit(Rectangle.Inflate(Shape, shadow, shadow), Screen.FromPoint(Cursor.Position).WorkingArea);
        MoveTo(shift.X, shift.Y);
    }

    protected override void OnMouseCaptureChanged(EventArgs args)
    {
        base.OnMouseCaptureChanged(args);
        if (!Capture && MouseButtons == MouseButtons.None && !dragging) pressed = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            doneTimer.Dispose();
            frameTimer.Dispose();
            captionFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
