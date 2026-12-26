using System;
using System.Drawing;
using System.Drawing.Drawing2D;

internal enum IconState
{
    Idle,
    Recording,
    Busy,
    Done
}

/// <summary>The app icon: a grey camera on a white disc with a grey ring. The floating circle and the EXE icon share this drawing.</summary>
internal static class RecordIcon
{
    internal static readonly Color Gray = Color.FromArgb(102, 102, 102);
    /// <summary>Only the stop square is red, so a running recording stands out.</summary>
    internal static readonly Color Red = Color.FromArgb(237, 28, 36);

    internal static void Draw(Graphics graphics, RectangleF bounds, IconState state)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

        float size = bounds.Width;
        float stroke = Stroke(size);
        RectangleF ring = RectangleF.Inflate(bounds, -stroke / 2, -stroke / 2);
        using (var white = new SolidBrush(Color.White)) graphics.FillEllipse(white, ring);
        using (var pen = new Pen(Gray, stroke)) graphics.DrawEllipse(pen, ring);
        DrawSymbol(graphics, bounds, state);
    }

    internal static float Stroke(float size)
    {
        return Math.Max(1.1f, size * 0.038f);
    }

    /// <summary>Draws the camera, the stop square or the check mark without the disc and the ring.</summary>
    internal static void DrawSymbol(Graphics graphics, RectangleF bounds, IconState state)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float size = bounds.Width;
        var center = new PointF(bounds.X + size / 2, bounds.Y + size / 2);

        if (state == IconState.Recording)
        {
            float side = size * 0.38f;
            using (var red = new SolidBrush(Red))
            using (GraphicsPath square = RoundedRectangle(center, side, side, side * 0.2f)) graphics.FillPath(red, square);
        }
        else if (state == IconState.Done)
        {
            using (var check = new Pen(Gray, size * 0.09f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                graphics.DrawLines(check, new[]
                {
                    new PointF(center.X - size * 0.19f, center.Y + size * 0.01f),
                    new PointF(center.X - size * 0.05f, center.Y + size * 0.15f),
                    new PointF(center.X + size * 0.20f, center.Y - size * 0.14f)
                });
        }
        else
        {
            DrawCamera(graphics, center, (size - Stroke(size)) / 2, Stroke(size), state == IconState.Busy ? Color.FromArgb(96, Gray) : Gray);
        }
    }

    /// <summary>Measured in units of a ring with radius 28.</summary>
    private static void DrawCamera(Graphics graphics, PointF center, float radius, float stroke, Color color)
    {
        float unit = radius / 28;
        using (var pen = new Pen(color, stroke))
        {
            using (GraphicsPath body = RoundedRectangle(center, 42 * unit, 26.4f * unit, 6 * unit)) graphics.DrawPath(pen, body);
            float lens = 6.4f * unit;
            graphics.DrawEllipse(pen, center.X - lens, center.Y - lens, 2 * lens, 2 * lens);
            // Below about 40 pixels the small oval would only be a smudge.
            if (unit < 0.7f) return;
            pen.Width = stroke * 0.73f;
            graphics.DrawEllipse(pen, center.X - 15.9f * unit, center.Y - 9.4f * unit, 5 * unit, 3.8f * unit);
        }
    }

    private static GraphicsPath RoundedRectangle(PointF center, float width, float height, float radius)
    {
        float left = center.X - width / 2, top = center.Y - height / 2, diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(left, top, diameter, diameter, 180, 90);
        path.AddArc(left + width - diameter, top, diameter, diameter, 270, 90);
        path.AddArc(left + width - diameter, top + height - diameter, diameter, diameter, 0, 90);
        path.AddArc(left, top + height - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
