using System;
using System.Drawing;
using System.Windows.Forms;

/// <summary>Quick Draw: a pen for the whole screen, with its toolbar and its keys Esc and Ctrl + Z.</summary>
internal sealed class QuickDraw : IDisposable
{
    private const int EscapeId = 21;
    private const int UndoId = 22;

    private readonly IntPtr keyWindow;
    private readonly DrawingCanvas canvas;
    private readonly DrawingBar bar;
    private bool keys;
    private bool suspended;

    internal event Action Finished;

    /// <summary>The drawing is above all other windows now, also above the circle.</summary>
    internal event Action Raised;

    /// <param name="keyWindow">The window that receives WM_HOTKEY.</param>
    /// <param name="workingArea">The screen for the toolbar.</param>
    internal QuickDraw(IntPtr keyWindow, Rectangle workingArea)
    {
        this.keyWindow = keyWindow;
        canvas = new DrawingCanvas();
        bar = new DrawingBar(workingArea);
        canvas.PenColor = bar.PenColor;
        canvas.Changed += delegate { bar.HasDrawing = !canvas.IsEmpty; };
        canvas.TypingChanged += OnTypingChanged;
        bar.Chosen += Choose;
        canvas.Show();
        bar.Show();
        UpdateKeys();
    }

    /// <summary>True where a click belongs to the drawing and not to the page below.</summary>
    internal bool Owns(Point point)
    {
        return !suspended && (!canvas.PassThrough || bar.Bounds.Contains(point));
    }

    /// <summary>Handles a WM_HOTKEY message if it belongs to Quick Draw.</summary>
    internal bool HandleKey(int id)
    {
        if (id == EscapeId) Finish();
        else if (id == UndoId) canvas.Undo();
        else return false;
        return true;
    }

    /// <summary>Makes room for an area selection. The drawing stays visible for a screenshot unless it is hidden.</summary>
    internal void Suspend(bool hideDrawing)
    {
        suspended = true;
        UpdateKeys();
        bar.Hide();
        canvas.PassThrough = true;
        if (hideDrawing) canvas.Hide();
    }

    internal void Resume()
    {
        if (!suspended) return;
        suspended = false;
        canvas.Show();
        bar.Show();
        ApplyTool();
        Raise();
    }

    internal void Raise()
    {
        Native.Raise(canvas.Handle);
        Native.Raise(bar.Handle);
        if (Raised != null) Raised();
    }

    private void OnTypingChanged()
    {
        UpdateKeys();
        // The program that gets the keyboard back may be an always-on-top window and cover the drawing.
        if (!canvas.IsTyping && !suspended) Raise();
    }

    private void Choose(DrawingTool tool)
    {
        if (tool == DrawingTool.Undo) canvas.Undo();
        else if (tool == DrawingTool.Clear) canvas.Clear();
        else if (tool == DrawingTool.Done) Finish();
        else ApplyTool();
    }

    private void ApplyTool()
    {
        canvas.PassThrough = bar.Tool == DrawingTool.Mouse;
        canvas.Tool = bar.Tool;
        canvas.PenColor = bar.PenColor;
        UpdateKeys();
    }

    /// <summary>With the normal mouse, Esc and Ctrl + Z belong to the program below, and while typing to the text.</summary>
    private void UpdateKeys()
    {
        UseKeys(!suspended && !canvas.PassThrough && !canvas.IsTyping);
    }

    private void UseKeys(bool use)
    {
        if (use == keys) return;
        keys = use;
        if (use)
        {
            Native.RegisterHotKey(keyWindow, EscapeId, 0, (uint)Keys.Escape);
            Native.RegisterHotKey(keyWindow, UndoId, 2, (uint)Keys.Z);
        }
        else
        {
            Native.UnregisterHotKey(keyWindow, EscapeId);
            Native.UnregisterHotKey(keyWindow, UndoId);
        }
    }

    private void Finish()
    {
        if (Finished != null) Finished();
    }

    public void Dispose()
    {
        canvas.TypingChanged -= OnTypingChanged;
        UseKeys(false);
        bar.Dispose();
        canvas.Dispose();
    }
}
