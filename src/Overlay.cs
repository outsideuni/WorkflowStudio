using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

/// <summary>Main flow and the buttons of the panel. By default only the circle is visible.</summary>
internal sealed class Overlay : Form
{
    private const int ContentWidth = 352;
    private const int ContentHeight = 292;
    private const int Margins = 16;
    private const string DefaultStatus = "Click the icon to close this panel.";

    private readonly string root = Native.DownloadsFolder();
    private readonly Bubble bubble = new Bubble();
    private readonly Shortcuts shortcuts = new Shortcuts(Shortcuts.DefaultFile);
    private readonly FlatButton shortcutAction;
    private readonly KeyBox shortcutKeys;
    private readonly FlatButton changeShortcut;
    private readonly FlatButton record;
    private readonly FlatCheckBox microphone;
    private readonly Label actionStatus;
    private readonly ToolStripMenuItem recordItem;
    private readonly Timer timer = new Timer { Interval = 250 };
    private readonly Timer fade = new Timer { Interval = 10 };
    private AppAction selectedAction = AppAction.Record;
    private QuickDraw drawing;
    private bool choosingKeys;
    private bool excludeFromCapture;
    private bool choosing;
    private bool finishing;
    private bool closeAfterExport;
    private ScrollCapture scrolling;
    private Recording current;

    internal static void Run()
    {
        var overlay = new Overlay();
        Application.Run(overlay.bubble);
    }

    internal Overlay()
    {
        Text = "Workflow Studio Overlay App";
        TopMost = true;
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(Theme.Px(ContentWidth), Theme.Px(ContentHeight));
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.White;
        ForeColor = Theme.Gray;
        Font = Theme.TextFont(12, false);
        KeyPreview = true;
        Opacity = 0;
        Owner = bubble;

        AddLabel("Keyboard shortcut", 0);
        shortcutAction = AddButton("", 0, 20, 148, ShowActionMenu);
        shortcutAction.Arrow = true;
        shortcutKeys = new KeyBox { Bounds = Scaled(154, 20, 122, 32) };
        changeShortcut = AddButton("Change", 282, 20, 70, ToggleKeyChoice);
        record = AddButton("Record", 0, 66, 173, ToggleRecording);
        record.Fill = Theme.Gray;
        AddButton("Downloads", 179, 66, 173, OpenDownloads);
        microphone = new FlatCheckBox
        {
            Text = "Record microphone with system audio",
            Checked = true,
            Bounds = Scaled(0, 104, ContentWidth, 26)
        };
        AddLabel("Screenshot and drawing", 136);
        AddButton("Copy", 0, 156, 173, delegate { SelectArea(AppAction.Copy); });
        AddButton("Save as PNG", 179, 156, 173, delegate { SelectArea(AppAction.Save); });
        AddButton("Quick Draw", 0, 194, 173, ToggleDrawing);
        AddButton("Scrolling screenshot", 179, 194, 173, delegate { SelectArea(AppAction.Scroll); });
        actionStatus = AddLabel(DefaultStatus, 233);
        AddButton("Quit", 0, 260, ContentWidth, bubble.Close);
        Controls.AddRange(new Control[] { shortcutKeys, microphone });

        var menu = new ContextMenuStrip();
        recordItem = AddMenuItem(menu, "Record", AppAction.Record);
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, "Copy screenshot", AppAction.Copy);
        AddMenuItem(menu, "Save screenshot as PNG", AppAction.Save);
        AddMenuItem(menu, "Quick Draw", AppAction.Draw);
        AddMenuItem(menu, "Scrolling screenshot", AppAction.Scroll);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Open Downloads", null, delegate { OpenDownloads(); });
        menu.Items.Add("Quit", null, delegate { bubble.Close(); });
        menu.Opened += delegate { Native.ExcludeFromCapture(menu.Handle); };

        bubble.ContextMenuStrip = menu;
        bubble.Caption = "Ready";
        bubble.Clicked += TogglePanel;
        bubble.Transformed += delegate { if (bubble.IsOpen) ShowContent(); };
        bubble.Dragged += PlaceContent;
        bubble.Shown += delegate { StartUp(); };
        bubble.FormClosing += OnBubbleClosing;
        bubble.FormClosed += delegate
        {
            if (drawing != null) drawing.Dispose();
            shortcuts.Unregister(Handle);
            timer.Dispose();
            fade.Dispose();
            Dispose();
        };
        timer.Tick += async delegate
        {
            if (current == null || finishing || choosing) return;
            if (current.CaptureEnded) await StopRecording();
            else ShowElapsed();
        };
        fade.Tick += delegate
        {
            Opacity = Math.Min(1, Opacity + 0.15);
            if (Opacity >= 1) fade.Stop();
        };
    }

    private void StartUp()
    {
        // The window handle receives the shortcuts even while the panel is closed.
        excludeFromCapture = Native.ExcludeFromCapture(Handle) && bubble.IsExcludedFromCapture;
        if (!excludeFromCapture) actionStatus.Text = "Windows can't hide this panel from captures.";
        shortcuts.Register(Handle);
        ShowShortcut();
    }

    private static Rectangle Scaled(int x, int y, int width, int height)
    {
        int left = Theme.Px(x), top = Theme.Px(y);
        return new Rectangle(left, top, Theme.Px(x + width) - left, Theme.Px(y + height) - top);
    }

    private FlatButton AddButton(string text, int x, int y, int width, Action action)
    {
        var button = new FlatButton { Text = text, Bounds = Scaled(x, y, width, 32) };
        button.Click += delegate { action(); };
        Controls.Add(button);
        return button;
    }

    private Label AddLabel(string text, int y)
    {
        var label = new Label { Text = text, AutoEllipsis = true, UseMnemonic = false, Bounds = Scaled(-3, y, ContentWidth + 3, 18) };
        Controls.Add(label);
        return label;
    }

    private ToolStripMenuItem AddMenuItem(ContextMenuStrip menu, string text, AppAction action)
    {
        var item = new ToolStripMenuItem(text, null, delegate { Run(action); });
        menu.Opening += delegate { item.ShortcutKeyDisplayString = shortcuts.Works(action) ? Shortcuts.Format(shortcuts[action]) : ""; };
        menu.Items.Add(item);
        return item;
    }

    private void Run(AppAction action)
    {
        if (action == AppAction.Record) ToggleRecording();
        else if (action == AppAction.Draw) ToggleDrawing();
        else SelectArea(action);
    }

    // ---- Panel ----

    private void TogglePanel()
    {
        if (bubble.IsOpen) ClosePanel();
        else bubble.Open(new Size(Theme.Px(ContentWidth + 2 * Margins), bubble.HeaderHeight + Theme.Px(ContentHeight + Margins)));
    }

    private void ClosePanel()
    {
        StopKeyChoice();
        fade.Stop();
        Hide();
        bubble.Collapse();
    }

    private void ShowContent()
    {
        PlaceContent();
        Opacity = 0;
        Show();
        fade.Start();
        Activate();
    }

    private void PlaceContent()
    {
        Rectangle panel = bubble.Shape;
        Location = new Point(panel.Left + Theme.Px(Margins), panel.Top + bubble.HeaderHeight);
    }

    // ---- Keyboard shortcuts ----

    private void ShowActionMenu()
    {
        StopKeyChoice();
        var menu = new ContextMenuStrip { ShowCheckMargin = true, ShowImageMargin = false };
        foreach (AppAction action in Shortcuts.Actions)
        {
            AppAction chosen = action;
            var item = new ToolStripMenuItem(Shortcuts.Name(action), null, delegate
            {
                selectedAction = chosen;
                ShowShortcut();
            });
            item.Checked = action == selectedAction;
            if (shortcuts[action] != Keys.None) item.ShortcutKeyDisplayString = Shortcuts.Format(shortcuts[action]);
            menu.Items.Add(item);
        }
        menu.Opened += delegate { Native.ExcludeFromCapture(menu.Handle); };
        menu.Closed += delegate { BeginInvoke(new Action(menu.Dispose)); };
        menu.Show(shortcutAction, new Point(0, shortcutAction.Height + 2));
    }

    private void ShowShortcut()
    {
        shortcutAction.Text = Shortcuts.Name(selectedAction);
        shortcutKeys.Text = Shortcuts.Format(shortcuts[selectedAction]);
        if (shortcuts[selectedAction] != Keys.None && !shortcuts.Works(selectedAction))
            actionStatus.Text = shortcutKeys.Text + " is taken by another program.";
    }

    private void ToggleKeyChoice()
    {
        if (choosingKeys)
        {
            StopKeyChoice();
            return;
        }
        // Otherwise the current shortcuts would start something instead of arriving here.
        shortcuts.Unregister(Handle);
        if (drawing != null) StopDrawing();
        choosingKeys = true;
        shortcutKeys.Active = true;
        shortcutKeys.Text = "Press keys …";
        changeShortcut.Text = "Cancel";
        actionStatus.Text = "Press the new keys. Del removes them, Esc cancels.";
        ActiveControl = null;
    }

    private void StopKeyChoice()
    {
        if (!choosingKeys) return;
        EndKeyChoice(DefaultStatus);
        shortcuts.Register(Handle);
        ShowShortcut();
    }

    private void EndKeyChoice(string status)
    {
        choosingKeys = false;
        shortcutKeys.Active = false;
        changeShortcut.Text = "Change";
        actionStatus.Text = status;
    }

    /// <summary>Takes a key press while the user chooses a shortcut.</summary>
    private void ChooseKeys(Keys combination)
    {
        Keys key = combination & Keys.KeyCode;
        if (combination == Keys.Escape)
        {
            StopKeyChoice();
            return;
        }
        if (Shortcuts.IsModifier(key))
        {
            shortcutKeys.Text = Shortcuts.Format(combination);
            return;
        }
        bool remove = combination == Keys.Delete || combination == Keys.Back;
        string problem = remove ? null : Shortcuts.Problem(combination);
        if (problem != null)
        {
            shortcutKeys.Text = "Press keys …";
            actionStatus.Text = problem;
            return;
        }
        EndKeyChoice(shortcuts.Assign(Handle, selectedAction, remove ? Keys.None : combination));
        shortcutKeys.Text = Shortcuts.Format(shortcuts[selectedAction]);
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keys)
    {
        if (choosingKeys)
        {
            ChooseKeys(keys);
            return true;
        }
        if (keys == Keys.Escape)
        {
            ClosePanel();
            return true;
        }
        return base.ProcessCmdKey(ref message, keys);
    }

    protected override void OnKeyUp(KeyEventArgs args)
    {
        base.OnKeyUp(args);
        if (!choosingKeys) return;
        // Windows reports the Print Screen key only when it is released.
        if (args.KeyCode == Keys.PrintScreen) ChooseKeys(args.KeyData);
        else if (Shortcuts.IsModifier(args.KeyCode)) shortcutKeys.Text = args.Modifiers == Keys.None ? "Press keys …" : Shortcuts.Format(args.Modifiers);
    }

    protected override void OnDeactivate(EventArgs args)
    {
        base.OnDeactivate(args);
        StopKeyChoice();
    }

    // ---- Quick Draw ----

    private void ToggleDrawing()
    {
        if (drawing != null)
        {
            StopDrawing();
            return;
        }
        if (choosing || scrolling != null) return;
        ClosePanel();
        try
        {
            drawing = new QuickDraw(Handle, Screen.FromControl(bubble).WorkingArea);
            drawing.Finished += StopDrawing;
            drawing.Raised += delegate { Native.Raise(bubble.Handle); };
            Native.Raise(bubble.Handle);
        }
        catch (Exception error)
        {
            ShowError(error);
        }
    }

    private void StopDrawing()
    {
        if (drawing == null) return;
        QuickDraw finished = drawing;
        drawing = null;
        // The toolbar may still be handling the click that ended the drawing.
        BeginInvoke(new Action(finished.Dispose));
    }

    // ---- Screenshots ----

    private async void SelectArea(AppAction action)
    {
        if (choosing || scrolling != null) return;
        choosing = true;
        StopKeyChoice();
        bool restorePanel = Visible;
        ScrollSession session = null;
        Hide();
        bubble.Hide();
        // A drawing belongs in a normal screenshot. On a scrolling page it would stand still.
        if (drawing != null) drawing.Suspend(action == AppAction.Scroll);
        try
        {
            Native.DwmFlush();
            Rectangle desktop = SystemInformation.VirtualScreen;
            string hint = action == AppAction.Scroll
                ? "Select an area without fixed bars, hold the mouse button and turn the wheel"
                : "Drag to select an area";
            using (Bitmap image = Screenshot.Capture(desktop))
            using (var selection = new SelectionWindow(image, desktop, hint))
            {
                if (selection.ShowDialog() != DialogResult.OK) return;
                if (selection.ScrollDelta == 0 && action != AppAction.Scroll)
                {
                    using (Bitmap output = image.Clone(selection.Selection, image.PixelFormat)) Export(action, output);
                    return;
                }
                Rectangle area = selection.Selection;
                area.Offset(desktop.Location);
                selection.Hide();
                if (drawing != null) drawing.Suspend(true);
                session = new ScrollSession(area);
                if (selection.ScrollDelta != 0)
                {
                    if (!await session.HoldAsync(selection.ScrollDelta)) return;
                    if (action != AppAction.Scroll && session.IsComplete)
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
            actionStatus.Text = "The selected area could not be processed.";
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

    private void Export(AppAction action, Bitmap image)
    {
        if (action == AppAction.Copy)
        {
            Screenshot.Copy(image);
            actionStatus.Text = "Copied · paste with Ctrl + V.";
        }
        else
        {
            Screenshot.Save(image, root);
            actionStatus.Text = "Screenshot saved to Downloads.";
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
                actionStatus.Text = "Scrolling screenshot done.";
                bubble.ShowDone();
            }
            Restore(restorePanel);
        };
        scrolling = capture;
        capture.Show();
    }

    private void Restore(bool panel)
    {
        if (drawing != null) drawing.Resume();
        bubble.Show();
        if (panel) Show();
        Native.Raise(bubble.Handle);
        if (panel) Native.Raise(Handle);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == Native.WmHotkey)
        {
            int id = message.WParam.ToInt32();
            AppAction? action = Shortcuts.FromId(id);
            if (action.HasValue) Run(action.Value);
            else if (drawing != null) drawing.HandleKey(id);
        }
        base.WndProc(ref message);
    }

    protected override void OnFormClosing(FormClosingEventArgs args)
    {
        // Alt + F4 or another program only closes the panel. "Quit" or the circle's menu ends the app.
        if (args.CloseReason == CloseReason.UserClosing || args.CloseReason == CloseReason.TaskManagerClosing)
        {
            args.Cancel = true;
            ClosePanel();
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
                throw new InvalidOperationException("Windows could not hide the panel from the recording.");
            var recording = new Recording(Recording.LocateFfmpeg(), root, IsOwnWindow);
            recording.Start(microphone.Checked);
            current = recording;
            timer.Start();
            record.Text = recordItem.Text = "Stop";
            record.Fill = RecordIcon.Red;
            microphone.Enabled = false;
            actionStatus.Text = shortcuts.Works(AppAction.Record) ? Shortcuts.Format(shortcuts[AppAction.Record]) + " stops the recording." : "Click Stop to finish the recording.";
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
            || (drawing != null && drawing.Owns(point))
            || (scrolling != null && scrolling.Visible && scrolling.Bounds.Contains(point));
    }

    private void ShowElapsed()
    {
        TimeSpan elapsed = current.Elapsed;
        bubble.Caption = String.Format("Recording  {0:00}:{1:00}:{2:00}", (int)elapsed.TotalHours, elapsed.Minutes, elapsed.Seconds);
    }

    private async Task StopRecording()
    {
        finishing = true;
        timer.Stop();
        record.Enabled = recordItem.Enabled = false;
        bubble.Caption = "Creating MP4 …";
        bubble.SetState(IconState.Busy);
        bool saved = false;
        try
        {
            string warning = await current.FinishAsync();
            saved = true;
            bubble.Caption = warning == null ? "Saved to Downloads" : "Saved · check the audio";
            actionStatus.Text = DefaultStatus;
            if (warning != null) MessageBox.Show(bubble, warning, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception error)
        {
            bubble.Caption = "Export failed";
            MessageBox.Show(bubble, error.Message + "\r\n\r\nRaw recording:\r\n" + current.Draft, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            current = null;
            finishing = false;
            microphone.Enabled = true;
            record.Enabled = recordItem.Enabled = true;
            record.Text = recordItem.Text = "Record";
            record.Fill = Theme.Gray;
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
