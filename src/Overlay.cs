using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

/// <summary>Bedienleiste und Ablaufsteuerung. Standardmäßig ist nur der Kreis sichtbar.</summary>
internal sealed class Overlay : Form
{
    private enum SelectionAction
    {
        Copy,
        Save,
        Scroll
    }

    private const int HotkeyId = 1;
    private const uint HotkeyModifiers = 0x4003; // Strg + Alt, ohne Tastenwiederholung
    private static readonly Color ButtonColor = Color.FromArgb(44, 52, 68);

    private readonly string root = Native.DownloadsFolder();
    private readonly Bubble bubble = new Bubble();
    private readonly Label state;
    private readonly Button record;
    private readonly CheckBox microphone;
    private readonly Label actionStatus;
    private readonly ToolStripMenuItem recordItem;
    private readonly Timer timer = new Timer { Interval = 250 };
    private bool excludeFromCapture;
    private bool shortcut;
    private bool choosing;
    private bool finishing;
    private bool closeAfterExport;
    private ScrollCapture scrolling;
    private Recording current;

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var overlay = new Overlay();
        Application.Run(overlay.bubble);
    }

    internal Overlay()
    {
        Text = "Workflow Studio";
        TopMost = true;
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(344, 294);
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(25, 29, 39);
        ForeColor = Color.WhiteSmoke;
        Font = new Font("Segoe UI", 9f);

        state = new Label
        {
            Text = "Bereit",
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            AutoEllipsis = true,
            Bounds = new Rectangle(12, 10, 320, 27)
        };
        record = AddButton("Aufnehmen", 12, 42, 154, ToggleRecording);
        AddButton("Downloads", 174, 42, 158, OpenDownloads);
        microphone = new CheckBox
        {
            Text = "Mikrofon zusätzlich zum Systemton",
            Checked = true,
            AutoSize = true,
            Location = new Point(12, 82)
        };
        var screenshotLabel = new Label
        {
            Text = "Screenshot",
            Bounds = new Rectangle(12, 111, 320, 20),
            ForeColor = Color.FromArgb(179, 197, 213)
        };
        AddButton("Kopieren", 12, 134, 154, delegate { SelectArea(SelectionAction.Copy); });
        AddButton("PNG in Downloads", 174, 134, 158, delegate { SelectArea(SelectionAction.Save); });
        AddButton("Scroll-Screenshot", 12, 178, 320, delegate { SelectArea(SelectionAction.Scroll); });
        actionStatus = new Label
        {
            Text = "Der Kreis öffnet und schließt dieses Fenster.",
            AutoEllipsis = true,
            Bounds = new Rectangle(12, 220, 320, 24),
            ForeColor = Color.FromArgb(179, 197, 213)
        };
        AddButton("Beenden", 12, 250, 320, bubble.Close);
        Controls.AddRange(new Control[] { state, microphone, screenshotLabel, actionStatus });

        var menu = new ContextMenuStrip();
        recordItem = new ToolStripMenuItem("Aufnehmen", null, delegate { ToggleRecording(); });
        menu.Items.Add(recordItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Screenshot kopieren", null, delegate { SelectArea(SelectionAction.Copy); });
        menu.Items.Add("Screenshot als PNG speichern", null, delegate { SelectArea(SelectionAction.Save); });
        menu.Items.Add("Scroll-Screenshot", null, delegate { SelectArea(SelectionAction.Scroll); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Downloads öffnen", null, delegate { OpenDownloads(); });
        menu.Items.Add("Beenden", null, delegate { bubble.Close(); });
        menu.Opened += delegate { Native.ExcludeFromCapture(menu.Handle); };

        bubble.ContextMenuStrip = menu;
        bubble.Clicked += TogglePanel;
        bubble.Dragged += delegate { if (Visible) PlacePanel(); };
        bubble.Shown += delegate { StartUp(); };
        bubble.FormClosing += OnBubbleClosing;
        bubble.FormClosed += delegate
        {
            if (shortcut) Native.UnregisterHotKey(Handle, HotkeyId);
            timer.Dispose();
            Dispose();
        };
        timer.Tick += async delegate
        {
            if (current == null || finishing || choosing) return;
            if (current.CaptureEnded) await StopRecording();
            else ShowElapsed();
        };
    }

    private void StartUp()
    {
        // Das Fenster-Handle empfängt das Tastenkürzel auch bei geschlossener Bedienleiste.
        excludeFromCapture = Native.ExcludeFromCapture(Handle) && bubble.IsExcludedFromCapture;
        if (!excludeFromCapture) actionStatus.Text = "Windows-Aufnahmeausschluss nicht verfügbar.";
        shortcut = Native.RegisterHotKey(Handle, HotkeyId, HotkeyModifiers, (uint)Keys.F9);
        if (shortcut) state.Text = "Bereit · Strg + Alt + F9";
    }

    private Button AddButton(string text, int x, int y, int width, Action action)
    {
        var button = new Button
        {
            Text = text,
            Bounds = new Rectangle(x, y, width, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = ButtonColor,
            ForeColor = Color.White
        };
        button.Click += delegate { action(); };
        Controls.Add(button);
        return button;
    }

    private void TogglePanel()
    {
        if (Visible)
        {
            Hide();
            return;
        }
        PlacePanel();
        Show();
        Activate();
    }

    private void PlacePanel()
    {
        Rectangle area = Screen.FromControl(bubble).WorkingArea;
        int y = bubble.Bottom + 4;
        if (y + Height > area.Bottom) y = bubble.Top - 4 - Height;
        Location = new Point(
            Math.Max(area.Left, Math.Min(bubble.Right - Width, area.Right - Width)),
            Math.Max(area.Top, Math.Min(y, area.Bottom - Height)));
    }

    private async void SelectArea(SelectionAction action)
    {
        if (choosing || scrolling != null) return;
        choosing = true;
        bool restorePanel = Visible;
        ScrollSession session = null;
        Hide();
        bubble.Hide();
        try
        {
            Native.DwmFlush();
            Rectangle desktop = SystemInformation.VirtualScreen;
            string hint = action == SelectionAction.Scroll
                ? "Bereich ohne feste Leisten aufziehen, Maustaste halten und mit dem Mausrad scrollen"
                : "Screenshot-Bereich aufziehen";
            using (Bitmap image = Screenshot.Capture(desktop))
            using (var selection = new SelectionWindow(image, desktop, hint))
            {
                if (selection.ShowDialog() != DialogResult.OK) return;
                if (selection.ScrollDelta == 0 && action != SelectionAction.Scroll)
                {
                    using (Bitmap output = image.Clone(selection.Selection, image.PixelFormat)) Export(action, output);
                    return;
                }
                Rectangle area = selection.Selection;
                area.Offset(desktop.Location);
                selection.Hide();
                session = new ScrollSession(area);
                if (selection.ScrollDelta != 0)
                {
                    if (!await session.HoldAsync(selection.ScrollDelta)) return;
                    if (action != SelectionAction.Scroll && session.IsComplete)
                    {
                        using (Bitmap output = session.Render()) Export(action, output);
                        return;
                    }
                }
            }
            ShowScrollCapture(session, restorePanel);
            session = null;
        }
        catch (Exception error)
        {
            actionStatus.Text = "Bereich konnte nicht verarbeitet werden.";
            bubble.Show();
            ShowError(error);
        }
        finally
        {
            if (session != null) session.Dispose();
            choosing = false;
            if (scrolling == null) Restore(restorePanel);
        }
    }

    private void Export(SelectionAction action, Bitmap image)
    {
        if (action == SelectionAction.Copy)
        {
            Screenshot.Copy(image);
            actionStatus.Text = "Kopiert · mit Strg + V einfügen.";
        }
        else
        {
            Screenshot.Save(image, root);
            actionStatus.Text = "Screenshot in Downloads gespeichert.";
        }
        bubble.ShowDone();
    }

    private void ShowScrollCapture(ScrollSession session, bool restorePanel)
    {
        var capture = new ScrollCapture(session, root);
        capture.FormClosed += delegate
        {
            scrolling = null;
            if (capture.Exported)
            {
                actionStatus.Text = "Scroll-Screenshot fertig.";
                bubble.ShowDone();
            }
            Restore(restorePanel);
        };
        scrolling = capture;
        capture.Show();
    }

    private void Restore(bool panel)
    {
        bubble.Show();
        if (panel) Show();
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == Native.WmHotkey && message.WParam.ToInt32() == HotkeyId) ToggleRecording();
        base.WndProc(ref message);
    }

    protected override void OnFormClosing(FormClosingEventArgs args)
    {
        // Das X klappt nur die Bedienleiste ein. Beendet wird über „Beenden“ oder das Kreismenü.
        if (args.CloseReason == CloseReason.UserClosing)
        {
            args.Cancel = true;
            Hide();
        }
        base.OnFormClosing(args);
    }

    private void OnBubbleClosing(object sender, FormClosingEventArgs args)
    {
        if (current == null && !finishing) return;
        args.Cancel = true;
        closeAfterExport = true;
        if (!finishing) ToggleRecording();
    }

    private async void ToggleRecording()
    {
        if (finishing || choosing) return;
        if (current != null)
        {
            await StopRecording();
            return;
        }
        try
        {
            if (!excludeFromCapture)
                throw new InvalidOperationException("Windows konnte die Bedienleiste nicht aus der Aufnahme ausblenden.");
            var recording = new Recording(Recording.LocateFfmpeg(), root, IsOwnWindow);
            recording.Start(microphone.Checked);
            current = recording;
            timer.Start();
            record.Text = recordItem.Text = "Stopp";
            record.BackColor = Color.FromArgb(164, 46, 65);
            microphone.Enabled = false;
            actionStatus.Text = shortcut ? "Strg + Alt + F9 beendet die Aufnahme." : "„Stopp“ beendet die Aufnahme.";
            bubble.SetState(IconState.Recording);
            ShowElapsed();
        }
        catch (Exception error)
        {
            ShowError(error);
        }
    }

    private bool IsOwnWindow(Point point)
    {
        return choosing
            || (bubble.Visible && bubble.Bounds.Contains(point))
            || (Visible && Bounds.Contains(point))
            || (scrolling != null && scrolling.Visible && scrolling.Bounds.Contains(point));
    }

    private void ShowElapsed()
    {
        TimeSpan elapsed = current.Elapsed;
        state.Text = String.Format("Aufnahme läuft · {0:00}:{1:00}:{2:00}", (int)elapsed.TotalHours, elapsed.Minutes, elapsed.Seconds);
    }

    private async Task StopRecording()
    {
        finishing = true;
        timer.Stop();
        record.Enabled = recordItem.Enabled = false;
        state.Text = "MP4 wird erstellt …";
        bubble.SetState(IconState.Busy);
        bool saved = false;
        try
        {
            string warning = await current.FinishAsync();
            saved = true;
            state.Text = warning == null ? "In Downloads gespeichert" : "Gespeichert · Audio prüfen";
            actionStatus.Text = "Der Kreis öffnet und schließt dieses Fenster.";
            if (warning != null) MessageBox.Show(bubble, warning, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception error)
        {
            state.Text = "Export fehlgeschlagen";
            MessageBox.Show(bubble, error.Message + "\r\n\r\nRohaufnahme:\r\n" + current.Draft, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            current = null;
            finishing = false;
            microphone.Enabled = true;
            record.Enabled = recordItem.Enabled = true;
            record.Text = recordItem.Text = "Aufnehmen";
            record.BackColor = ButtonColor;
            bubble.SetState(IconState.Idle);
            if (saved) bubble.ShowDone();
            if (closeAfterExport) bubble.BeginInvoke(new Action(bubble.Close));
        }
    }

    private void OpenDownloads()
    {
        try
        {
            Directory.CreateDirectory(root);
            Process.Start(root);
        }
        catch (Exception error)
        {
            ShowError(error);
        }
    }

    private void ShowError(Exception error)
    {
        MessageBox.Show(bubble, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
