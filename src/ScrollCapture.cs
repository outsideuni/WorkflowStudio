using System;
using System.Drawing;
using System.Windows.Forms;

/// <summary>Kleine Bedienleiste neben dem Scrollbereich: weiter scrollen, erfassen, ausgeben.</summary>
internal sealed class ScrollCapture : Form
{
    private readonly ScrollSession session;
    private readonly Label status;

    /// <summary>True, sobald das lange Bild kopiert oder gespeichert wurde.</summary>
    internal bool Exported { get; private set; }

    internal ScrollCapture(ScrollSession session, string downloads)
    {
        this.session = session;
        Text = "Scroll-Screenshot";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(420, 104);
        BackColor = Color.FromArgb(25, 29, 39);
        ForeColor = Color.WhiteSmoke;
        Font = new Font("Segoe UI", 9f);

        status = new Label
        {
            Text = session.Status,
            Bounds = new Rectangle(12, 8, 396, 42),
            TextAlign = ContentAlignment.MiddleLeft
        };
        Controls.Add(status);
        AddButton("Erfassen", 12, 126, session.CaptureNow);
        AddButton("Kopieren", 147, 126, delegate { Finish(Screenshot.Copy); });
        AddButton("PNG speichern", 282, 126, delegate { Finish(delegate(Bitmap image) { Screenshot.Save(image, downloads); }); });

        Location = FindCorner(session.Area);
        session.StatusChanged += ShowStatus;
        if (!Native.ExcludeFromCapture(Handle))
        {
            Dispose();
            throw new InvalidOperationException("Windows konnte die Scroll-Bedienleiste nicht ausblenden.");
        }
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    /// <summary>Wählt die Bildschirmecke, in der die Leiste den Scrollbereich am wenigsten verdeckt.</summary>
    private Point FindCorner(Rectangle area)
    {
        Rectangle screen = Screen.FromRectangle(area).WorkingArea;
        int left = screen.Left + 8, right = screen.Right - Width - 8;
        int top = screen.Top + 8, bottom = screen.Bottom - Height - 8;
        Point best = Point.Empty;
        int bestOverlap = Int32.MaxValue;
        foreach (Point corner in new[] { new Point(right, top), new Point(left, top), new Point(right, bottom), new Point(left, bottom) })
        {
            Rectangle overlap = Rectangle.Intersect(new Rectangle(corner, Size), area);
            if (overlap.Width * overlap.Height >= bestOverlap) continue;
            bestOverlap = overlap.Width * overlap.Height;
            best = corner;
        }
        return best;
    }

    private void AddButton(string label, int x, int width, Action action)
    {
        var button = new Button
        {
            Text = label,
            Bounds = new Rectangle(x, 58, width, 34),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(44, 52, 68)
        };
        button.Click += delegate { action(); };
        Controls.Add(button);
    }

    private void ShowStatus()
    {
        status.Text = session.Status;
    }

    private void Finish(Action<Bitmap> export)
    {
        try
        {
            using (Bitmap output = session.Render()) export(output);
            Exported = true;
            Close();
        }
        catch (Exception error)
        {
            status.Text = error.Message;
        }
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keys)
    {
        if (keys != Keys.Escape) return base.ProcessCmdKey(ref message, keys);
        Close();
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            session.StatusChanged -= ShowStatus;
            session.Dispose();
        }
        base.Dispose(disposing);
    }
}
