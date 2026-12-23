using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

/// <summary>
/// Beobachtet das Mausrad über einem festen Bildschirmbereich und erfasst ihn laufend,
/// solange die Seite darunter scrollt. Die Mausereignisse gehen unverändert an die Seite.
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

    /// <summary>False, wenn zuletzt ein Abschnitt nicht angefügt werden konnte.</summary>
    internal bool IsComplete { get; private set; }

    internal static bool IsLargeEnough(Rectangle area)
    {
        return area.Width >= 80 && area.Height >= 96;
    }

    internal ScrollSession(Rectangle area)
    {
        if (!IsLargeEnough(area))
            throw new InvalidOperationException("Ziehe einen größeren Scrollbereich auf, damit Abschnitte überlappen können.");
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
                ? "Nach jedem Scrollschritt auf „Erfassen“ klicken."
                : "Scrolle mit dem Mausrad nach unten. Die Seite wird dabei laufend erfasst.";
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
    /// Scrollt die Seite, solange die Maustaste gehalten wird. Liefert true nach dem Loslassen
    /// und false, wenn mit Esc abgebrochen wurde.
    /// </summary>
    internal Task<bool> HoldAsync(int firstDelta)
    {
        hold = new TaskCompletionSource<bool>();
        buttonHeld = true;
        UpdateFrame();
        Native.ActivateWindowAt(Cursor.Position);
        NoteScroll();
        // Die erste Raste hat das Auswahlfenster verbraucht. Die Seite bekommt sie hier nachgereicht.
        Native.SendWheel(firstDelta);
        return hold.Task;
    }

    /// <summary>Erfasst den aktuellen Stand sofort.</summary>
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
            // Mitten in der Scrollanimation darf ein Bild unbrauchbar sein, das nächste passt meist wieder.
            if (result == StitchResult.NoOverlap && !settled) return;
            IsComplete = result == StitchResult.Added || result == StitchResult.Unchanged;
            switch (result)
            {
                case StitchResult.Added:
                    Status = stitch.Height + " px erfasst · weiter scrollen oder Ergebnis ausgeben.";
                    break;
                case StitchResult.Unchanged:
                    if (settled)
                        Status = stitch.Height + " px erfasst · kein neuer Abschnitt sichtbar.";
                    break;
                case StitchResult.NoOverlap:
                    Status = "Keine eindeutige Überlappung. Etwas zurückscrollen, dann in kleineren Schritten weiter.";
                    break;
                case StitchResult.Limit:
                    Status = "Maximale Bildgröße erreicht. Das bisherige Bild kann ausgegeben werden.";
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
        if (buttonHeld) text += IsComplete ? "   ·   Loslassen: fertig, Esc: abbrechen" : "   ·   Zu schnell, bitte etwas zurückscrollen";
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
