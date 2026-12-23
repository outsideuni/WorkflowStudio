using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

/// <summary>
/// Bereichsauswahl über einem Standbild des Desktops. Dreht jemand bei gehaltener Maustaste am Rad,
/// endet die Auswahl mit <see cref="ScrollDelta"/> und die echte Seite darunter kann scrollen.
/// </summary>
internal sealed class SelectionWindow : Form
{
    internal static readonly Color Accent = Color.FromArgb(171, 238, 198);

    private const int WmGetMinMaxInfo = 0x0024;
    private const int WmDpiChanged = 0x02E0;

    private readonly Bitmap desktopImage;
    private readonly Rectangle desktopBounds;
    private readonly Rectangle hintMonitor;
    private readonly string hint;
    private Point origin;
    private Point current;
    private bool dragging;
    private bool tooSmallToScroll;

    /// <summary>Gewählter Bereich relativ zum virtuellen Desktop.</summary>
    internal Rectangle Selection { get; private set; }

    /// <summary>Raddrehung, mit der das Scrollen begonnen hat. 0 bei einer normalen Auswahl.</summary>
    internal int ScrollDelta { get; private set; }

    internal SelectionWindow(Bitmap image, Rectangle bounds, string hint)
    {
        desktopImage = image;
        this.hint = hint;
        desktopBounds = bounds;
        Rectangle monitor = Screen.FromPoint(Cursor.Position).Bounds;
        monitor.Offset(-bounds.X, -bounds.Y);
        hintMonitor = monitor;

        Text = "Bereich auswählen";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        Cursor = Cursors.Cross;
        KeyPreview = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Bounds = bounds;
        if (!Native.ExcludeFromCapture(Handle))
        {
            Dispose();
            throw new InvalidOperationException("Windows konnte das Auswahlfenster nicht von Aufnahmen ausschließen.");
        }
    }

    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        if (desktopBounds.Width > 0)
            base.SetBoundsCore(desktopBounds.X, desktopBounds.Y, desktopBounds.Width, desktopBounds.Height, BoundsSpecified.All);
        else
            base.SetBoundsCore(x, y, width, height, specified);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmDpiChanged) return;
        base.WndProc(ref message);
        if (message.Msg != WmGetMinMaxInfo || desktopBounds.Width <= 0) return;
        var info = (Native.MinMaxInfo)Marshal.PtrToStructure(message.LParam, typeof(Native.MinMaxInfo));
        info.MaxTrackSize.X = desktopBounds.Width;
        info.MaxTrackSize.Y = desktopBounds.Height;
        Marshal.StructureToPtr(info, message.LParam, false);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics graphics = e.Graphics;
        graphics.DrawImageUnscaled(desktopImage, 0, 0);
        Rectangle selection = SelectionBounds();
        using (var shade = new SolidBrush(Color.FromArgb(105, 11, 16, 20)))
        {
            if (dragging && selection.Width > 0 && selection.Height > 0)
            {
                using (var outside = new Region(ClientRectangle))
                {
                    outside.Exclude(selection);
                    graphics.FillRegion(shade, outside);
                }
                using (var pen = new Pen(Accent, 2))
                    graphics.DrawRectangle(pen, selection.X, selection.Y, selection.Width - 1, selection.Height - 1);
                string label = tooSmallToScroll
                    ? "Zum Scrollen den Bereich größer aufziehen"
                    : String.Format("{0} × {1} px   ·   Halten + Mausrad scrollt", selection.Width, selection.Height);
                DrawTag(graphics, label, selection.X + 4, selection.Y + 4, ClientRectangle);
            }
            else
            {
                graphics.FillRectangle(shade, ClientRectangle);
                DrawTag(graphics, hint + "   ·   Esc zum Abbrechen", hintMonitor.X + 16, hintMonitor.Y + 18, hintMonitor);
            }
        }
    }

    internal static void DrawTag(Graphics graphics, string text, int x, int y, Rectangle limit)
    {
        using (var font = new Font("Segoe UI Semibold", 10f))
        using (var background = new SolidBrush(Color.FromArgb(22, 29, 34)))
        {
            Size size = TextRenderer.MeasureText(graphics, text, font, Size.Empty, TextFormatFlags.NoPadding);
            var tag = new Rectangle(x, y, size.Width + 22, size.Height + 12);
            tag.Offset(Math.Min(0, limit.Right - tag.Right), Math.Min(0, limit.Bottom - tag.Bottom));
            graphics.FillRectangle(background, tag);
            tag.Inflate(-11, -6);
            TextRenderer.DrawText(graphics, text, font, tag, Color.White, TextFormatFlags.NoPadding);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            DialogResult = DialogResult.Cancel;
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        origin = current = e.Location;
        dragging = true;
        tooSmallToScroll = false;
        Capture = true;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!dragging || current == e.Location) return;
        current = e.Location;
        tooSmallToScroll = false;
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (!dragging || e.Delta >= 0) return;
        Rectangle selection = SelectionBounds();
        if (!ScrollSession.IsLargeEnough(selection))
        {
            tooSmallToScroll = true;
            Invalidate();
            return;
        }
        ScrollDelta = e.Delta;
        Accept(selection);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!dragging || e.Button != MouseButtons.Left) return;
        current = e.Location;
        Rectangle selection = SelectionBounds();
        if (selection.Width < 2 || selection.Height < 2)
        {
            dragging = false;
            Capture = false;
            Invalidate();
            return;
        }
        Accept(selection);
    }

    private void Accept(Rectangle selection)
    {
        Selection = selection;
        dragging = false;
        Capture = false;
        DialogResult = DialogResult.OK;
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!dragging || Capture) return;
        dragging = false;
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keys)
    {
        if (keys != Keys.Escape) return base.ProcessCmdKey(ref message, keys);
        DialogResult = DialogResult.Cancel;
        return true;
    }

    private Rectangle SelectionBounds()
    {
        Rectangle selection = Rectangle.FromLTRB(
            Math.Min(origin.X, current.X), Math.Min(origin.Y, current.Y),
            Math.Max(origin.X, current.X), Math.Max(origin.Y, current.Y));
        return Rectangle.Intersect(ClientRectangle, selection);
    }
}
