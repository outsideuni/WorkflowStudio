using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

/// <summary>
/// Watches the mouse wheel over a fixed screen area and keeps capturing it
/// while the page below scrolls. Mouse events reach the page unchanged.
/// </summary>
internal sealed class ScrollSession : IDisposable
{
    private const int TickInterval = 40;
    private const int CaptureInterval = 120;
    private const int SettleTime = 500;

    private readonly Rectangle area;
    private readonly ScrollStitch stitch;
    private readonly SelectionFrame frame;
    private readonly Native.MouseProcedure mouseCallback;
    private readonly Timer timer = new Timer { Interval = TickInterval };
    private readonly Stopwatch sinceScroll = new Stopwatch();
    private readonly Stopwatch sinceCapture = new Stopwatch();
    private IntPtr hook;
    private bool scrolling;
    private bool buttonHeld;
    private bool disposed;
    private TaskCompletionSource<bool> hold;

    internal event Action StatusChanged;

    internal Rectangle Area { get { return area; } }
    internal string Status { get; private set; }

    /// <summary>False if the last section could not be added.</summary>
    internal bool IsComplete { get; private set; }

    internal static bool IsLargeEnough(Rectangle area)
    {
        return area.Width >= 80 && area.Height >= 96;
    }

    internal ScrollSession(Rectangle area)
    {
        if (!IsLargeEnough(area))
            throw new InvalidOperationException("Select a larger area so that the sections can overlap.");
        this.area = area;
        IsComplete = true;
        Native.DwmFlush();
        using (Bitmap first = Screenshot.Capture(area)) stitch = new ScrollStitch(first);
        try
        {
            frame = new SelectionFrame(area);
            mouseCallback = OnMouse;
            hook = Native.SetWindowsHookEx(Native.WhMouseLowLevel, mouseCallback, Native.GetModuleHandle(null), 0);
            Status = hook == IntPtr.Zero
                ? "Click Capture after each scroll step."
                : "Scroll down with the mouse wheel. The page is captured as you go.";
            timer.Tick += delegate { Tick(); };
            UpdateFrame();
            frame.Show();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>
    /// Scrolls the page while the mouse button is held. Returns true after the button is released
    /// and false if it was cancelled with Esc.
    /// </summary>
    internal Task<bool> HoldAsync(int firstDelta)
    {
        hold = new TaskCompletionSource<bool>();
        buttonHeld = true;
        UpdateFrame();
        Native.ActivateWindowAt(Cursor.Position);
        NoteScroll();
        // The selection window consumed the first wheel step, so it is passed on to the page here.
        Native.SendWheel(firstDelta);
        return hold.Task;
    }

    /// <summary>Captures the current state immediately.</summary>
    internal void CaptureNow()
    {
        scrolling = false;
        CaptureFrame(true);
    }

    internal Bitmap Render()
    {
        if (scrolling) CaptureNow();
        return stitch.Render();
    }

    private IntPtr OnMouse(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && message.ToInt32() == Native.WmMouseWheel && (buttonHeld || area.Contains(Native.MousePoint(data))))
            NoteScroll();
        return Native.CallNextHookEx(hook, code, message, data);
    }

    private void NoteScroll()
    {
        if (!scrolling) sinceCapture.Restart();
        scrolling = true;
        sinceScroll.Restart();
        timer.Start();
    }

    private void Tick()
    {
        if (hold != null)
        {
            if (Native.IsKeyDown((int)Keys.Escape))
            {
                EndHold(false);
                return;
            }
            if (buttonHeld && !Native.IsPrimaryButtonDown()) buttonHeld = false;
        }
        if (scrolling)
        {
            bool settled = sinceScroll.ElapsedMilliseconds >= SettleTime;
            if (settled) scrolling = false;
            if (settled || sinceCapture.ElapsedMilliseconds >= CaptureInterval) CaptureFrame(settled);
        }
        if (hold != null)
        {
            if (!buttonHeld && !scrolling) EndHold(true);
        }
        else if (!scrolling)
        {
            timer.Stop();
        }
    }

    private void EndHold(bool completed)
    {
        timer.Stop();
        buttonHeld = false;
        TaskCompletionSource<bool> finished = hold;
        hold = null;
        UpdateFrame();
        finished.TrySetResult(completed);
    }

    private void CaptureFrame(bool settled)
    {
        try
        {
            Native.DwmFlush();
            StitchResult result;
            using (Bitmap image = Screenshot.Capture(area)) result = stitch.Add(image);
            // A frame may be unusable in the middle of a scroll animation. The next one usually fits again.
            if (result == StitchResult.NoOverlap && !settled) return;
            IsComplete = result == StitchResult.Added || result == StitchResult.Unchanged;
            switch (result)
            {
                case StitchResult.Added:
                    Status = stitch.Height + " px captured · keep scrolling, or copy or save the result.";
                    break;
                case StitchResult.Unchanged:
                    if (settled)
                        Status = stitch.Height + " px captured · nothing new visible.";
                    break;
                case StitchResult.NoOverlap:
                    Status = "No clear overlap. Scroll back a little, then continue in smaller steps.";
                    break;
                case StitchResult.Limit:
                    Status = "Maximum image size reached. You can copy or save the image so far.";
                    break;
            }
        }
        catch (Exception error)
        {
            IsComplete = false;
            Status = error.Message;
        }
        finally
        {
            sinceCapture.Restart();
        }
        UpdateFrame();
        if (StatusChanged != null) StatusChanged();
    }

    private void UpdateFrame()
    {
        string text = stitch.Height + " px";
        if (buttonHeld) text += IsComplete ? "   ·   Release: done, Esc: cancel" : "   ·   Too fast, scroll back a little";
        frame.SetLabel(text);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (hook != IntPtr.Zero)
        {
            Native.UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }
        timer.Dispose();
        if (frame != null) frame.Dispose();
        stitch.Dispose();
    }
}
