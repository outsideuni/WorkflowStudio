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

/// <summary>Das App-Symbol: weiße Scheibe, roter Ring, roter Punkt. Kreis-Overlay und EXE-Symbol teilen sich die Zeichnung.</summary>
internal static class RecordIcon
{
    internal static readonly Color Red = Color.FromArgb(237, 28, 36);

    internal static void Draw(Graphics graphics, RectangleF bounds, IconState state)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

        float size = bounds.Width;
        float stroke = Math.Max(1.25f, size * 0.05f);
        RectangleF ring = RectangleF.Inflate(bounds, -stroke / 2, -stroke / 2);
        var center = new PointF(bounds.X + size / 2, bounds.Y + size / 2);

        using (var white = new SolidBrush(Color.White)) graphics.FillEllipse(white, ring);
        using (var pen = new Pen(Red, stroke)) graphics.DrawEllipse(pen, ring);

        using (var red = new SolidBrush(state == IconState.Busy ? Color.FromArgb(96, Red) : Red))
        {
            if (state == IconState.Recording)
            {
                float side = size * 0.38f;
                using (GraphicsPath square = RoundedSquare(center, side, side * 0.2f)) graphics.FillPath(red, square);
            }
            else if (state == IconState.Done)
            {
                using (var check = new Pen(Red, size * 0.09f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    graphics.DrawLines(check, new[]
                    {
                        new PointF(center.X - size * 0.19f, center.Y + size * 0.01f),
                        new PointF(center.X - size * 0.05f, center.Y + size * 0.15f),
                        new PointF(center.X + size * 0.20f, center.Y - size * 0.14f)
                    });
            }
            else
            {
                float dot = size * 0.46f;
                graphics.FillEllipse(red, center.X - dot / 2, center.Y - dot / 2, dot, dot);
            }
        }
    }

    private static GraphicsPath RoundedSquare(PointF center, float side, float radius)
    {
        float left = center.X - side / 2, top = center.Y - side / 2, diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(left, top, diameter, diameter, 180, 90);
        path.AddArc(left + side - diameter, top, diameter, diameter, 270, 90);
        path.AddArc(left + side - diameter, top + side - diameter, diameter, diameter, 0, 90);
        path.AddArc(left, top + side - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
