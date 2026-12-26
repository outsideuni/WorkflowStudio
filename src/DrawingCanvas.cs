using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

/// <summary>A transparent window over all screens to draw on. Recordings and screenshots show the drawing.</summary>
internal sealed class DrawingCanvas : Form
{
    private sealed class Stroke
    {
        public Color Color;
        public bool Arrow;
        /// <summary>Null for lines and arrows. The first point is the top left corner of the text.</summary>
        public string Text;
        public SizeF TextSize;
        public readonly List<PointF> Points = new List<PointF>();
    }

    private const int WmGetMinMaxInfo = 0x0024;
    private const int WmMouseActivate = 0x0021;
    private const int WmDpiChanged = 0x02E0;
    private const int NoActivate = 3;
    private const int GwlExStyle = -20;

    /// <summary>Almost invisible, but enough for Windows to send the mouse here instead of to the page below.</summary>
    private static readonly Color Glass = Color.FromArgb(1, 0, 0, 0);

    private readonly Rectangle desktop = SystemInformation.VirtualScreen;
    private readonly float width = Theme.Px(5);
    private readonly LayeredSurface surface;
    private readonly List<Stroke> strokes = new List<Stroke>();
    private Stroke current;
    private bool passThrough;
    private Color color;
    private IntPtr penCursor;
    private DrawingTool tool = DrawingTool.Pen;

    private readonly Font font = Theme.TextFont(26, true);
    private readonly float lineHeight = Theme.Px(35);
    private readonly float halo = Theme.Px(5);
    private readonly StringFormat textFormat = new StringFormat(StringFormat.GenericTypographic)
    {
        FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap | StringFormatFlags.NoClip
    };
    private readonly Timer blink = new Timer { Interval = SystemInformation.CaretBlinkTime > 0 ? SystemInformation.CaretBlinkTime : 530 };
    private TextInput input;
    private Stroke editing;
    private string originalText;
    private IntPtr previousWindow;
    private bool showCaret;
    private bool textPressed;
    private bool textMoved;
    private Stroke grabbed;
    private Point grabbedAt;
    private PointF grabbedFrom;

    /// <summary>Pen, Arrow or Text.</summary>
    internal DrawingTool Tool
    {
        get { return tool; }
        set
        {
            if (tool == value) return;
            tool = value;
            EndText(true);
            ShowCursor();
        }
    }

    /// <summary>True while the keyboard belongs to a text on the screen.</summary>
    internal bool IsTyping { get { return editing != null; } }

    internal event Action TypingChanged;

    internal bool IsEmpty { get { return strokes.Count == 0; } }

    internal event Action Changed;

    internal DrawingCanvas()
    {
        Text = "Quick Draw";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        Bounds = desktop;
        surface = new LayeredSurface(desktop.Size);
        surface.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        surface.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        surface.Graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        blink.Tick += delegate
        {
            showCaret = !showCaret;
            if (editing != null) Refresh(Extent(editing));
        };
        Repaint(new Rectangle(Point.Empty, desktop.Size));
    }

    /// <summary>Lets the mouse reach the windows below while the drawing stays visible.</summary>
    internal bool PassThrough
    {
        get { return passThrough; }
        set
        {
            passThrough = value;
            if (value) EndText(true);
            if (!IsHandleCreated) return;
            int style = Native.GetWindowLong(Handle, GwlExStyle);
            Native.SetWindowLong(Handle, GwlExStyle, value ? style | Native.WsExTransparent : style & ~Native.WsExTransparent);
        }
    }

    internal Color PenColor
    {
        get { return color; }
        set
        {
            color = value;
            if (editing != null)
            {
                editing.Color = value;
                Refresh(Extent(editing));
            }
            IntPtr previous = penCursor;
            using (Bitmap image = DrawPen(value)) penCursor = Native.CreateCursor(image, new Point(Theme.Px(2), Theme.Px(29)));
            ShowCursor();
            if (previous != IntPtr.Zero) Native.DestroyIcon(previous);
        }
    }

    private void ShowCursor()
    {
        if (tool == DrawingTool.Text) Cursor = Cursors.IBeam;
        else Cursor = penCursor == IntPtr.Zero ? Cursors.Cross : new Cursor(penCursor);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= Native.WsExLayered | Native.WsExNoActivate | Native.WsExToolWindow | (passThrough ? Native.WsExTransparent : 0);
            return parameters;
        }
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        if (desktop.Width > 0) base.SetBoundsCore(desktop.X, desktop.Y, desktop.Width, desktop.Height, BoundsSpecified.All);
        else base.SetBoundsCore(x, y, width, height, specified);
    }

    protected override void OnHandleCreated(EventArgs args)
    {
        base.OnHandleCreated(args);
        surface.Show(Handle, desktop.Location);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmDpiChanged) return;
        if (message.Msg == WmMouseActivate)
        {
            // The program below keeps the keyboard.
            message.Result = (IntPtr)NoActivate;
            return;
        }
        base.WndProc(ref message);
        if (message.Msg != WmGetMinMaxInfo || desktop.Width <= 0) return;
        var info = (Native.MinMaxInfo)Marshal.PtrToStructure(message.LParam, typeof(Native.MinMaxInfo));
        info.MaxTrackSize.X = desktop.Width;
        info.MaxTrackSize.Y = desktop.Height;
        Marshal.StructureToPtr(info, message.LParam, false);
    }

    internal void Undo()
    {
        if (editing != null)
        {
            EndText(false);
            return;
        }
        if (current != null || strokes.Count == 0) return;
        Rectangle area = Extent(strokes[strokes.Count - 1]);
        strokes.RemoveAt(strokes.Count - 1);
        Refresh(area);
        NotifyChanged();
    }

    internal void Clear()
    {
        if (current != null) return;
        EndText(false);
        strokes.Clear();
        Refresh(new Rectangle(Point.Empty, desktop.Size));
        NotifyChanged();
    }

    // ---- Mouse ----

    protected override void OnMouseDown(MouseEventArgs args)
    {
        if (args.Button != MouseButtons.Left) return;
        if (tool == DrawingTool.Text)
        {
            PressText(args.Location);
            return;
        }
        current = new Stroke { Color = color, Arrow = tool == DrawingTool.Arrow };
        current.Points.Add(args.Location);
        strokes.Add(current);
        Capture = true;
        if (!current.Arrow) Refresh(Extent(current));
    }

    protected override void OnMouseMove(MouseEventArgs args)
    {
        if (textPressed) DragText(args.Location);
        if (current == null) return;
        PointF last = current.Points[current.Points.Count - 1];
        if (Math.Abs(last.X - args.X) + Math.Abs(last.Y - args.Y) < 2) return;
        if (current.Arrow)
        {
            Rectangle before = Extent(current);
            if (current.Points.Count > 1) current.Points.RemoveAt(1);
            current.Points.Add(args.Location);
            Refresh(Rectangle.Union(before, Extent(current)));
            return;
        }
        current.Points.Add(args.Location);
        // Only the last two sections change, so long lines stay fast.
        int from = Math.Max(0, current.Points.Count - 4);
        Refresh(Extent(current.Points.GetRange(from, current.Points.Count - from), width));
    }

    protected override void OnMouseUp(MouseEventArgs args)
    {
        if (args.Button != MouseButtons.Left) return;
        if (textPressed) ReleaseText(args.Location);
        else Finish();
    }

    protected override void OnMouseCaptureChanged(EventArgs args)
    {
        base.OnMouseCaptureChanged(args);
        if (Capture) return;
        textPressed = false;
        Finish();
    }

    private void Finish()
    {
        if (current == null) return;
        Stroke finished = current;
        current = null;
        // A click without movement leaves a dot with the pen, but no arrow.
        if (finished.Arrow && finished.Points.Count < 2) strokes.Remove(finished);
        NotifyChanged();
    }

    private void NotifyChanged()
    {
        if (Changed != null) Changed();
    }

    // ---- Text ----

    private void PressText(Point point)
    {
        textPressed = true;
        textMoved = false;
        grabbed = strokes.FindLast(stroke => stroke.Text != null && Extent(stroke).Contains(point));
        grabbedAt = point;
        if (grabbed != null) grabbedFrom = grabbed.Points[0];
    }

    /// <summary>Dragging a text moves it.</summary>
    private void DragText(Point point)
    {
        if (grabbed == null) return;
        Size slop = SystemInformation.DragSize;
        if (!textMoved && Math.Abs(point.X - grabbedAt.X) <= slop.Width && Math.Abs(point.Y - grabbedAt.Y) <= slop.Height) return;
        textMoved = true;
        Rectangle before = Extent(grabbed);
        grabbed.Points[0] = new PointF(grabbedFrom.X + point.X - grabbedAt.X, grabbedFrom.Y + point.Y - grabbedAt.Y);
        Refresh(Rectangle.Union(before, Extent(grabbed)));
    }

    /// <summary>A click starts a new text, or changes the one below the mouse.</summary>
    private void ReleaseText(Point point)
    {
        textPressed = false;
        if (textMoved) return;
        if (grabbed != null && grabbed == editing)
        {
            input.MoveCursor(CharacterAt(editing, point));
            return;
        }
        EndText(true);
        Stroke stroke = grabbed;
        if (stroke == null)
        {
            stroke = new Stroke { Color = color, Text = "" };
            stroke.Points.Add(new PointF(point.X, point.Y - lineHeight / 2));
            strokes.Add(stroke);
        }
        BeginText(stroke);
        if (grabbed != null) input.MoveCursor(CharacterAt(stroke, point));
    }

    private void BeginText(Stroke stroke)
    {
        editing = stroke;
        originalText = stroke.Text;
        previousWindow = Native.GetForegroundWindow();
        input = new TextInput(stroke.Text, new Point(desktop.X + (int)stroke.Points[0].X, desktop.Y + (int)stroke.Points[0].Y));
        input.Edited += ShowText;
        input.Completed += EndText;
        input.Show();
        input.Activate();
        blink.Start();
        ShowText();
        NotifyChanged();
        if (TypingChanged != null) TypingChanged();
    }

    private void ShowText()
    {
        if (editing == null) return;
        Rectangle before = Extent(editing);
        editing.Text = input.Value;
        Measure(editing);
        KeepOnScreen(editing);
        showCaret = true;
        blink.Stop();
        blink.Start();
        Refresh(Rectangle.Union(before, Extent(editing)));
    }

    /// <summary>Leaves the text on the screen, or restores what was there before.</summary>
    private void EndText(bool keep)
    {
        if (editing == null) return;
        Stroke finished = editing;
        TextInput closing = input;
        // Windows may report later that it is no longer active. That must not end the next text.
        closing.Completed -= EndText;
        Rectangle area = Extent(finished);
        editing = null;
        input = null;
        blink.Stop();
        if (!keep)
        {
            finished.Text = originalText;
            Measure(finished);
        }
        if (finished.Text.Trim() == "") strokes.Remove(finished);
        Refresh(Rectangle.Union(area, Extent(finished)));
        // The program that had the keyboard before gets it back, unless the user has already switched to another one.
        if (Native.GetForegroundWindow() == closing.Handle && previousWindow != IntPtr.Zero) Native.SetForegroundWindow(previousWindow);
        closing.Hide();
        // The text box may still be handling the key that ended the text.
        if (IsHandleCreated && !Disposing) BeginInvoke(new Action(closing.Dispose));
        else closing.Dispose();
        NotifyChanged();
        if (TypingChanged != null) TypingChanged();
    }

    private static string[] Lines(string text)
    {
        return text.Replace("\r", "").Replace('\t', ' ').Split('\n');
    }

    private float WidthOf(string text)
    {
        return text == "" ? 0 : surface.Graphics.MeasureString(text, font, PointF.Empty, textFormat).Width;
    }

    private void Measure(Stroke stroke)
    {
        string[] lines = Lines(stroke.Text);
        float widest = 0;
        foreach (string line in lines) widest = Math.Max(widest, WidthOf(line));
        stroke.TextSize = new SizeF(widest, lines.Length * lineHeight);
    }

    /// <summary>A long text moves to the left instead of leaving the screen.</summary>
    private void KeepOnScreen(Stroke stroke)
    {
        PointF corner = stroke.Points[0];
        Rectangle screen = Screen.FromPoint(new Point(desktop.X + (int)corner.X, desktop.Y + (int)corner.Y)).Bounds;
        screen.Offset(-desktop.X, -desktop.Y);
        stroke.Points[0] = new PointF(
            Math.Max(screen.Left + halo, Math.Min(corner.X, screen.Right - halo - stroke.TextSize.Width)),
            Math.Max(screen.Top, Math.Min(corner.Y, screen.Bottom - stroke.TextSize.Height)));
    }

    /// <summary>The position in the text box that belongs to a point on the screen.</summary>
    private int CharacterAt(Stroke stroke, Point point)
    {
        string[] lines = stroke.Text.Split('\n');
        int row = Math.Max(0, Math.Min(lines.Length - 1, (int)((point.Y - stroke.Points[0].Y) / lineHeight))), index = 0;
        for (int i = 0; i < row; i++) index += lines[i].Length + 1;
        string line = lines[row].TrimEnd('\r');
        float x = point.X - stroke.Points[0].X;
        int column = 0;
        while (column < line.Length && (WidthOf(line.Substring(0, column)) + WidthOf(line.Substring(0, column + 1))) / 2 < x) column++;
        return index + column;
    }

    private void DrawText(Graphics graphics, Stroke stroke)
    {
        PointF corner = stroke.Points[0];
        if (stroke == editing && input.SelectionLength > 0) DrawSelection(graphics, corner);
        // The outline keeps the text readable on every background.
        Color outline = stroke.Color.GetBrightness() < 0.45f || stroke.Color == RecordIcon.Red ? Color.White : Color.FromArgb(40, 40, 40);
        using (var path = new GraphicsPath())
        using (var pen = new Pen(outline, halo) { LineJoin = LineJoin.Round })
        using (var brush = new SolidBrush(stroke.Color))
        {
            float y = corner.Y;
            foreach (string line in Lines(stroke.Text))
            {
                if (line != "") path.AddString(line, font.FontFamily, (int)font.Style, font.Size, new PointF(corner.X, y), textFormat);
                y += lineHeight;
            }
            if (stroke == editing && showCaret)
            {
                string[] before = Lines(input.Value.Substring(0, input.SelectionStart + input.SelectionLength));
                path.AddRectangle(new RectangleF(corner.X + WidthOf(before[before.Length - 1]), corner.Y + (before.Length - 1) * lineHeight + Theme.Px(4), Theme.Px(2), lineHeight - Theme.Px(6)));
            }
            path.FillMode = FillMode.Winding;
            graphics.DrawPath(pen, path);
            graphics.FillPath(brush, path);
        }
    }

    private void DrawSelection(Graphics graphics, PointF corner)
    {
        int from = input.SelectionStart, to = from + input.SelectionLength, start = 0;
        float y = corner.Y;
        using (var brush = new SolidBrush(Color.FromArgb(170, 201, 224, 247)))
            foreach (string line in input.Value.Split('\n'))
            {
                string text = line.TrimEnd('\r');
                int first = Math.Max(0, Math.Min(text.Length, from - start)), last = Math.Max(0, Math.Min(text.Length, to - start));
                float left = WidthOf(text.Substring(0, first));
                if (last > first) graphics.FillRectangle(brush, corner.X + left, y, WidthOf(text.Substring(0, last)) - left, lineHeight);
                start += line.Length + 1;
                y += lineHeight;
            }
    }

    // ---- Drawing ----

    private void Refresh(Rectangle area)
    {
        area.Intersect(new Rectangle(Point.Empty, desktop.Size));
        if (area.Width <= 0 || area.Height <= 0) return;
        Repaint(area);
        if (IsHandleCreated) surface.Show(Handle, desktop.Location, area);
    }

    private void Repaint(Rectangle area)
    {
        Graphics graphics = surface.Graphics;
        graphics.SetClip(area);
        graphics.CompositingMode = CompositingMode.SourceCopy;
        using (var glass = new SolidBrush(Glass)) graphics.FillRectangle(glass, area);
        graphics.CompositingMode = CompositingMode.SourceOver;
        foreach (Stroke stroke in strokes)
            if (Extent(stroke).IntersectsWith(area)) Draw(graphics, stroke);
        graphics.ResetClip();
        graphics.Flush(FlushIntention.Sync);
    }

    private void Draw(Graphics graphics, Stroke stroke)
    {
        if (stroke.Text != null)
        {
            DrawText(graphics, stroke);
            return;
        }
        List<PointF> points = stroke.Points;
        using (var brush = new SolidBrush(stroke.Color))
        using (var pen = new Pen(stroke.Color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            if (stroke.Arrow)
            {
                if (points.Count > 1) DrawArrow(graphics, pen, brush, points[0], points[1]);
                return;
            }
            if (points.Count == 1)
            {
                graphics.FillEllipse(brush, points[0].X - width / 2, points[0].Y - width / 2, width, width);
                return;
            }
            // Curves between the middles of the mouse steps look smooth without changing what is already drawn.
            using (var path = new GraphicsPath())
            {
                PointF from = points[0];
                for (int i = 1; i < points.Count - 1; i++)
                {
                    PointF to = Middle(points[i], points[i + 1]), bend = points[i];
                    path.AddBezier(from, new PointF(from.X + (bend.X - from.X) * 2 / 3, from.Y + (bend.Y - from.Y) * 2 / 3),
                        new PointF(to.X + (bend.X - to.X) * 2 / 3, to.Y + (bend.Y - to.Y) * 2 / 3), to);
                    from = to;
                }
                path.AddLine(from, points[points.Count - 1]);
                graphics.DrawPath(pen, path);
            }
        }
    }

    private void DrawArrow(Graphics graphics, Pen pen, Brush brush, PointF from, PointF to)
    {
        float dx = to.X - from.X, dy = to.Y - from.Y;
        float length = (float)Math.Sqrt(dx * dx + dy * dy);
        if (length < 1) return;
        dx /= length;
        dy /= length;
        float head = Math.Min(width * 4.5f, length), side = head * 0.5f;
        var neck = new PointF(to.X - dx * head, to.Y - dy * head);
        if (length > head) graphics.DrawLine(pen, from, new PointF(neck.X + dx * width / 2, neck.Y + dy * width / 2));
        graphics.FillPolygon(brush, new[] { to, new PointF(neck.X - dy * side, neck.Y + dx * side), new PointF(neck.X + dy * side, neck.Y - dx * side) });
    }

    private static PointF Middle(PointF one, PointF two)
    {
        return new PointF((one.X + two.X) / 2, (one.Y + two.Y) / 2);
    }

    private Rectangle Extent(Stroke stroke)
    {
        if (stroke.Text != null)
            return Rectangle.Ceiling(RectangleF.FromLTRB((float)Math.Floor(stroke.Points[0].X - halo), (float)Math.Floor(stroke.Points[0].Y - halo),
                stroke.Points[0].X + stroke.TextSize.Width + 2 * halo, stroke.Points[0].Y + stroke.TextSize.Height + halo));
        return Extent(stroke.Points, stroke.Arrow ? width * 3 : width);
    }

    private static Rectangle Extent(List<PointF> points, float margin)
    {
        float left = points[0].X, right = left, top = points[0].Y, bottom = top;
        foreach (PointF point in points)
        {
            left = Math.Min(left, point.X);
            right = Math.Max(right, point.X);
            top = Math.Min(top, point.Y);
            bottom = Math.Max(bottom, point.Y);
        }
        return Rectangle.Ceiling(RectangleF.FromLTRB((float)Math.Floor(left - margin), (float)Math.Floor(top - margin), right + margin, bottom + margin));
    }

    /// <summary>The mouse pointer: a pen with a tip in the current color.</summary>
    private static Bitmap DrawPen(Color color)
    {
        int side = Theme.Px(32);
        var image = new Bitmap(side, side, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TranslateTransform(Theme.Px(2), Theme.Px(29));
            graphics.RotateTransform(45);
            graphics.ScaleTransform(side / 32f, side / 32f);
            var body = new[] { new PointF(-4, -11), new PointF(-4, -32), new PointF(4, -32), new PointF(4, -11) };
            var tip = new[] { new PointF(0, 0), new PointF(-4, -11), new PointF(4, -11) };
            using (var white = new SolidBrush(Color.White)) graphics.FillPolygon(white, body);
            using (var ink = new SolidBrush(color)) graphics.FillPolygon(ink, tip);
            using (var outline = new Pen(Theme.Gray, 1.4f) { LineJoin = LineJoin.Round })
            {
                graphics.DrawPolygon(outline, body);
                graphics.DrawPolygon(outline, tip);
            }
        }
        return image;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) EndText(true);
        base.Dispose(disposing);
        if (!disposing) return;
        blink.Dispose();
        font.Dispose();
        textFormat.Dispose();
        surface.Dispose();
        if (penCursor != IntPtr.Zero) Native.DestroyIcon(penCursor);
        penCursor = IntPtr.Zero;
    }
}

/// <summary>An image with transparency that stays in memory, so that a window can update small parts of it quickly.</summary>
internal sealed class LayeredSurface : IDisposable
{
    private readonly Size size;
    private readonly Bitmap image;
    private IntPtr memory;
    private IntPtr bitmap;
    private IntPtr previous;

    internal Graphics Graphics { get; private set; }

    internal LayeredSurface(Size size)
    {
        this.size = size;
        IntPtr bits;
        Native.CreateSurface(size, out memory, out bitmap, out previous, out bits);
        image = new Bitmap(size.Width, size.Height, size.Width * 4, PixelFormat.Format32bppPArgb, bits);
        Graphics = Graphics.FromImage(image);
    }

    internal void Show(IntPtr window, Point location)
    {
        Show(window, location, new Rectangle(Point.Empty, size));
    }

    internal void Show(IntPtr window, Point location, Rectangle changed)
    {
        if (!Native.UpdateSurface(window, memory, location, size, changed)) throw new Win32Exception();
    }

    public void Dispose()
    {
        if (memory == IntPtr.Zero) return;
        Graphics.Dispose();
        image.Dispose();
        Native.DeleteSurface(memory, bitmap, previous);
        memory = IntPtr.Zero;
    }
}
