using System;
using System.Drawing;
using System.Windows.Forms;

/// <summary>Rahmen um den Scrollbereich. Maus und Mausrad gehen durch ihn hindurch an die Seite.</summary>
internal sealed class SelectionFrame : Form
{
    private const int Border = 3;
    private string label = "";

    internal SelectionFrame(Rectangle area)
    {
        Text = "Scrollbereich";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        BackColor = Color.Magenta;
        TransparencyKey = Color.Magenta;
        Bounds = Rectangle.Inflate(area, Border, Border);
        if (!Native.ExcludeFromCapture(Handle))
        {
            Dispose();
            throw new InvalidOperationException("Windows konnte den Scroll-Rahmen nicht von Aufnahmen ausschließen.");
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= Native.WsExLayered | Native.WsExTransparent | Native.WsExNoActivate | Native.WsExToolWindow;
            return parameters;
        }
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    internal void SetLabel(string text)
    {
        if (label == text) return;
        label = text;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using (var pen = new Pen(SelectionWindow.Accent, Border))
            e.Graphics.DrawRectangle(pen, 1, 1, Width - Border, Height - Border);
        SelectionWindow.DrawTag(e.Graphics, label, Border + 4, Border + 4, ClientRectangle);
    }
}
