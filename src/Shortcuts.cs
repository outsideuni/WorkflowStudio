using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

/// <summary>Everything a keyboard shortcut can start.</summary>
internal enum AppAction
{
    Record,
    Copy,
    Save,
    Draw,
    Scroll
}

/// <summary>One global keyboard shortcut per action. The choice is kept in the user's profile.</summary>
internal sealed class Shortcuts
{
    private const int FirstId = 1;
    private const uint NoRepeat = 0x4000;

    internal static readonly AppAction[] Actions = (AppAction[])Enum.GetValues(typeof(AppAction));

    private readonly string file;
    private readonly Dictionary<AppAction, Keys> keys = new Dictionary<AppAction, Keys>();
    private readonly HashSet<AppAction> registered = new HashSet<AppAction>();

    internal Shortcuts(string file)
    {
        this.file = file;
        foreach (AppAction action in Actions) keys[action] = Keys.None;
        keys[AppAction.Record] = Keys.Control | Keys.Alt | Keys.F9;
        Load();
    }

    internal static string DefaultFile
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Workflow Studio", "shortcuts.txt"); }
    }

    internal static string Name(AppAction action)
    {
        switch (action)
        {
            case AppAction.Record: return "Record";
            case AppAction.Copy: return "Copy";
            case AppAction.Save: return "Save as PNG";
            case AppAction.Scroll: return "Scrolling screenshot";
            default: return "Quick Draw";
        }
    }

    internal Keys this[AppAction action] { get { return keys[action]; } }

    /// <summary>False if another program owns the keys, so pressing them does nothing here.</summary>
    internal bool Works(AppAction action)
    {
        return registered.Contains(action);
    }

    internal void Register(IntPtr window)
    {
        foreach (AppAction action in Actions)
        {
            Keys combination = keys[action];
            if (combination == Keys.None || registered.Contains(action)) continue;
            uint modifiers = NoRepeat;
            if ((combination & Keys.Alt) != 0) modifiers |= 1;
            if ((combination & Keys.Control) != 0) modifiers |= 2;
            if ((combination & Keys.Shift) != 0) modifiers |= 4;
            if (Native.RegisterHotKey(window, FirstId + (int)action, modifiers, (uint)(combination & Keys.KeyCode))) registered.Add(action);
        }
    }

    internal void Unregister(IntPtr window)
    {
        foreach (AppAction action in registered) Native.UnregisterHotKey(window, FirstId + (int)action);
        registered.Clear();
    }

    /// <summary>Finds the action for a WM_HOTKEY message.</summary>
    internal static AppAction? FromId(int id)
    {
        int index = id - FirstId;
        return index >= 0 && index < Actions.Length ? (AppAction?)Actions[index] : null;
    }

    /// <summary>
    /// Assigns new keys, or none. Call it while nothing is registered. Returns a note for the user.
    /// The old keys stay if the new ones belong to another program.
    /// </summary>
    internal string Assign(IntPtr window, AppAction action, Keys combination)
    {
        Keys previous = keys[action];
        AppAction? owner = null;
        if (combination != Keys.None)
            foreach (AppAction other in Actions)
                if (other != action && keys[other] == combination) owner = other;
        if (owner.HasValue) keys[owner.Value] = Keys.None;
        keys[action] = combination;
        Register(window);
        if (combination != Keys.None && !Works(action))
        {
            keys[action] = previous;
            if (owner.HasValue) keys[owner.Value] = combination;
            Register(window);
            return Format(combination) + " is taken by another program.";
        }
        string note = Save();
        if (note != null) return note;
        if (combination == Keys.None) return Name(action) + " has no shortcut now.";
        return Format(combination) + " starts " + Name(action) + (owner.HasValue ? ", no longer " + Name(owner.Value) : "") + ".";
    }

    /// <summary>Explains why keys can't be a global shortcut. Null if they can.</summary>
    internal static string Problem(Keys combination)
    {
        Keys key = combination & Keys.KeyCode;
        bool control = (combination & Keys.Control) != 0, alt = (combination & Keys.Alt) != 0, shift = (combination & Keys.Shift) != 0;
        bool standalone = key >= Keys.F1 && key <= Keys.F24 || key == Keys.PrintScreen || key == Keys.Pause || key == Keys.Scroll;
        if (alt && (key == Keys.F4 || key == Keys.Tab || key == Keys.Escape || key == Keys.Space) || control && key == Keys.Escape)
            return "Windows needs " + Format(combination) + ". Try other keys.";
        if (standalone) return null;
        if (!control && !alt) return "Add Ctrl or Alt to " + Format(key) + ".";
        // Taking Ctrl + C away from every other program would break copying.
        if (control && !alt && !shift) return "Other apps use " + Format(combination) + ". Add Shift or Alt.";
        if (control && alt && Native.TypesCharacter(key, shift))
            return Format(combination) + " types a character here. Try other keys.";
        return null;
    }

    internal static bool IsModifier(Keys key)
    {
        return key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin
            || key >= Keys.LShiftKey && key <= Keys.RMenu;
    }

    internal static string Format(Keys combination)
    {
        if (combination == Keys.None) return "Not set";
        string text = "";
        if ((combination & Keys.Control) != 0) text += "Ctrl+";
        if ((combination & Keys.Alt) != 0) text += "Alt+";
        if ((combination & Keys.Shift) != 0) text += "Shift+";
        Keys key = combination & Keys.KeyCode;
        return IsModifier(key) || key == Keys.None ? text : text + KeyName(key);
    }

    private static string KeyName(Keys key)
    {
        if (key >= Keys.D0 && key <= Keys.D9) return ((char)key).ToString();
        if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return "Num " + (key - Keys.NumPad0);
        switch (key)
        {
            case Keys.PrintScreen: return "PrtScn";
            case Keys.PageDown: return "PgDn";
            case Keys.PageUp: return "PgUp";
            case Keys.Enter: return "Enter";
            case Keys.Back: return "Backspace";
            case Keys.Delete: return "Del";
            case Keys.Scroll: return "ScrLk";
            case Keys.Multiply: return "Num *";
            case Keys.Add: return "Num +";
            case Keys.Subtract: return "Num -";
            case Keys.Divide: return "Num /";
            case Keys.Decimal: return "Num .";
        }
        char character = Native.KeyCharacter(key);
        return character > ' ' ? Char.ToUpperInvariant(character).ToString() : key.ToString();
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(file)) return;
            foreach (string line in File.ReadAllLines(file))
            {
                string[] parts = line.Split(new[] { '=' }, 2);
                AppAction action;
                Keys combination;
                if (parts.Length != 2 || !Enum.TryParse(parts[0].Trim(), out action) || !Enum.TryParse(parts[1].Trim(), out combination)) continue;
                if (!keys.ContainsKey(action)) continue;
                keys[action] = combination == Keys.None || Problem(combination) == null ? combination : Keys.None;
            }
        }
        catch (IOException)
        {
            // The defaults apply.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private string Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllLines(file, Actions.Select(action => action + " = " + keys[action]));
            return null;
        }
        catch (IOException error)
        {
            return "Works until you quit. Saving failed: " + error.Message;
        }
        catch (UnauthorizedAccessException error)
        {
            return "Works until you quit. Saving failed: " + error.Message;
        }
    }
}
