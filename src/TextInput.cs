using System;
using System.Drawing;
using System.Windows.Forms;

/// <summary>
/// Receives the keyboard while text is typed on the screen. The window itself is invisible, <see cref="DrawingCanvas"/> shows the text.
/// A real text box behind it makes pasting, dictation and all keyboard layouts work as usual.
/// </summary>
internal sealed class TextInput : Form
{
    private sealed class Box : TextBox
    {
        private const int WmKeyDown = 0x0100;
        private const int WmChar = 0x0102;

        internal event Action Edited;

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if ((message.Msg == WmKeyDown || message.Msg == WmChar) && Edited != null) Edited();
        }
    }

    private readonly Box box;

    /// <summary>The text, the cursor or the selection has changed.</summary>
    internal event Action Edited;

    /// <summary>The user is done. False discards the change.</summary>
    internal event Action<bool> Completed;

    internal int SelectionStart { get { return box.SelectionStart; } }
    internal int SelectionLength { get { return box.SelectionLength; } }
    internal string Value { get { return box.Text; } }

    internal TextInput(string text, Point location)
    {
        Text = "Quick Draw text";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        Opacity = 0;
        Bounds = new Rectangle(location, new Size(Theme.Px(40), Theme.Px(30)));
        box = new Box { Multiline = true, WordWrap = false, BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, MaxLength = 2000, Text = text };
        box.Select(text.Length, 0);
        box.TextChanged += delegate { NotifyEdited(); };
        box.Edited += NotifyEdited;
        Controls.Add(box);
    }

    internal void MoveCursor(int index)
    {
        box.Select(index, 0);
        NotifyEdited();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= Native.WsExToolWindow;
            return parameters;
        }
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keys)
    {
        if (keys == Keys.Enter) Complete(true);
        else if (keys == Keys.Escape) Complete(false);
        else if (keys == (Keys.Control | Keys.A)) box.SelectAll();
        else return base.ProcessCmdKey(ref message, keys);
        NotifyEdited();
        return true;
    }

    protected override void OnDeactivate(EventArgs args)
    {
        base.OnDeactivate(args);
        Complete(true);
    }

    private void Complete(bool keep)
    {
        if (Completed != null) Completed(keep);
    }

    private void NotifyEdited()
    {
        if (Edited != null) Edited();
    }
}
