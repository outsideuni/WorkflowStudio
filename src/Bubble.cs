using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

/// <summary>The floating circle. Click opens the panel, dragging moves it, right-click shows the menu.</summary>
internal sealed class Bubble : Form
{
    private const int LogicalDiameter = 56;
    private const int LogicalShadow = 6;

    private readonly int diameter;
    private readonly int shadow;
    private readonly Timer doneTimer = new Timer { Interval = 1500 };
    private IconState state = IconState.Idle;
    private bool showDone;
    private bool pressed;
    private bool dragging;
    private Point pressedAt;
    private Point startLocation;

    internal event Action Clicked;
    internal event Action Dragged;

    internal bool IsExcludedFromCapture { get; private set; }

    internal Bubble()
    {
        float scale;
        using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero)) scale = screen.DpiX / 96f;
        diameter = (int)Math.Round(LogicalDiameter * scale);
        shadow = (int)Math.Round(LogicalShadow * scale);

        Text = "Workflow Studio";
        AccessibleName = "Open Workflow Studio";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        TopMost = true;
        Cursor = Cursors.Hand;
        using (var icon = typeof(Bubble).Assembly.GetManifestResourceStream("WorkflowStudio.ico"))
            if (icon != null) Icon = new Icon(icon);

        Rectangle area = Screen.PrimaryScreen.WorkingArea;
        int side = diameter + 2 * shadow;
        Bounds = new Rectangle(area.Right - side - 10, area.Top + 10, side, side);
        doneTimer.Tick += delegate
        {
            doneTimer.Stop();
            showDone = false;
            Render();
        };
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

    protected override void OnHandleCreated(EventArgs args)
    {
        base.OnHandleCreated(args);
        IsExcludedFromCapture = Native.ExcludeFromCapture(Handle);
        Render();
    }

    private void Render()
    {
        if (!IsHandleCreated) return;
        using (Bitmap image = Draw(diameter, shadow, showDone && state == IconState.Idle ? IconState.Done : state))
            Native.SetLayeredImage(Handle, image, Location);
        // Windows creates borderless windows wider at first. The image sets the real size.
        UpdateBounds();
    }

    internal static Bitmap Draw(int diameter, int shadow, IconState state)
    {
        int side = diameter + 2 * shadow;
        var image = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            // A soft shadow makes the circle stand out on white pages too.
            for (int ring = shadow; ring > 0; ring--)
                using (var brush = new SolidBrush(Color.FromArgb(9, 0, 0, 0)))
                    graphics.FillEllipse(brush, shadow - ring, shadow - ring + 1, diameter + 2 * ring - 1, diameter + 2 * ring - 1);
            RecordIcon.Draw(graphics, new RectangleF(shadow, shadow, diameter, diameter), state);
        }
        return image;
    }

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
        startLocation = Location;
    }

    protected override void OnMouseMove(MouseEventArgs args)
    {
        base.OnMouseMove(args);
        if (!pressed) return;
        Point position = Cursor.Position;
        Size slop = SystemInformation.DragSize;
        if (!dragging && Math.Abs(position.X - pressedAt.X) <= slop.Width && Math.Abs(position.Y - pressedAt.Y) <= slop.Height) return;
        dragging = true;
        Location = new Point(startLocation.X + position.X - pressedAt.X, startLocation.Y + position.Y - pressedAt.Y);
        if (Dragged != null) Dragged();
    }

    protected override void OnMouseUp(MouseEventArgs args)
    {
        base.OnMouseUp(args);
        if (args.Button != MouseButtons.Left || !pressed) return;
        pressed = false;
        if (!dragging)
        {
            if (Clicked != null) Clicked();
            return;
        }
        dragging = false;
        Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(
            Math.Max(area.Left, Math.Min(Left, area.Right - Width)),
            Math.Max(area.Top, Math.Min(Top, area.Bottom - Height)));
        if (Dragged != null) Dragged();
    }

    protected override void OnMouseCaptureChanged(EventArgs args)
    {
        base.OnMouseCaptureChanged(args);
        if (!Capture && MouseButtons == MouseButtons.None && !dragging) pressed = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) doneTimer.Dispose();
        base.Dispose(disposing);
    }
}
