using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Native
{
    internal const int WhMouseLowLevel = 14;
    internal const int WmMouseWheel = 0x020A;
    internal const int WmHotkey = 0x0312;

    internal const int WsExTransparent = 0x00000020;
    internal const int WsExToolWindow = 0x00000080;
    internal const int WsExLayered = 0x00080000;
    internal const int WsExNoActivate = 0x08000000;

    private const uint ExcludeAffinity = 0x11;
    private const uint SourceCopyWithLayers = 0x40CC0020;
    private const uint MouseEventWheel = 0x0800;
    private const uint AncestorRoot = 2;
    private const int SwapButtonMetric = 23;

    internal delegate IntPtr MouseProcedure(int code, IntPtr message, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    internal struct MinMaxInfo
    {
        public Point Reserved;
        public Point MaxSize;
        public Point MaxPosition;
        public Point MinTrackSize;
        public Point MaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BlendFunction
    {
        public byte Operation;
        public byte Flags;
        public byte SourceAlpha;
        public byte AlphaFormat;
    }

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern IntPtr SetWindowsHookEx(int type, MouseProcedure callback, IntPtr module, uint thread);

    [DllImport("user32.dll")]
    internal static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    internal static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    internal static extern IntPtr GetModuleHandle(string module);

    [DllImport("user32.dll")]
    private static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    internal static extern bool UnregisterHotKey(IntPtr window, int id);

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(ref Guid folder, uint flags, IntPtr token, out IntPtr path);

    [DllImport("dwmapi.dll")]
    internal static extern int DwmFlush();

    [DllImport("user32.dll")]
    internal static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    internal static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint code, uint type);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ToUnicode(uint key, uint scan, byte[] state, [Out] char[] text, int size, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint flags, int x, int y, int data, UIntPtr extra);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr context);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool BitBlt(IntPtr target, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, uint operation);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr context);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr context);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr context, IntPtr item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr item);

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        public bool IsIcon;
        public int HotspotX;
        public int HotspotY;
        public IntPtr Mask;
        public IntPtr Color;
    }

    [DllImport("user32.dll")]
    private static extern bool GetIconInfo(IntPtr icon, out IconInfo info);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CreateIconIndirect(ref IconInfo info);

    [DllImport("user32.dll")]
    internal static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref Point position, ref Size size, IntPtr source, ref Point sourcePosition, int key, ref BlendFunction blend, int flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public int Compression;
        public int ImageSize;
        public int XPerMeter;
        public int YPerMeter;
        public int ColorsUsed;
        public int ColorsImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct UpdateInfo
    {
        public int Size;
        public IntPtr Screen;
        public IntPtr Position;
        public IntPtr WindowSize;
        public IntPtr Source;
        public IntPtr SourcePosition;
        public int Key;
        public IntPtr Blend;
        public int Flags;
        public IntPtr Changed;
    }

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateDIBSection(IntPtr context, ref BitmapHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindowIndirect(IntPtr window, ref UpdateInfo info);

    [DllImport("user32.dll")]
    internal static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    internal static extern int SetWindowLong(IntPtr window, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(uint action, uint parameter, out bool value, uint flags);

    /// <summary>The "Animation effects" switch in the Windows settings.</summary>
    internal static bool AnimationsEnabled()
    {
        bool enabled;
        return !SystemParametersInfo(0x1042, 0, out enabled, 0) || enabled;
    }

    internal static bool ExcludeFromCapture(IntPtr window)
    {
        // WDA_EXCLUDEFROMCAPTURE exists since Windows 10 version 2004.
        return Environment.OSVersion.Version.Build >= 19041 && SetWindowDisplayAffinity(window, ExcludeAffinity);
    }

    internal static Point MousePoint(IntPtr data)
    {
        return new Point(Marshal.ReadInt32(data), Marshal.ReadInt32(data, 4));
    }

    internal static bool IsKeyDown(int key)
    {
        return (GetAsyncKeyState(key) & 0x8000) != 0;
    }

    /// <summary>Physical state of the primary mouse button, even if the buttons are swapped.</summary>
    internal static bool IsPrimaryButtonDown()
    {
        return IsKeyDown(GetSystemMetrics(SwapButtonMetric) != 0 ? 0x02 : 0x01);
    }

    /// <summary>Puts a window above the other topmost windows and leaves the keyboard where it is.</summary>
    internal static void Raise(IntPtr window)
    {
        SetWindowPos(window, new IntPtr(-1), 0, 0, 0, 0, 0x0013);
    }

    /// <summary>The character on a key of the current keyboard layout, or 0.</summary>
    internal static char KeyCharacter(Keys key)
    {
        return (char)(MapVirtualKey((uint)key, 2) & 0x7FFF);
    }

    /// <summary>Tells whether Ctrl + Alt with this key types something. AltGr + Q is @ on a German keyboard, for example.</summary>
    internal static bool TypesCharacter(Keys key, bool shift)
    {
        var state = new byte[256];
        state[(int)Keys.ControlKey] = state[(int)Keys.Menu] = 0x80;
        if (shift) state[(int)Keys.ShiftKey] = 0x80;
        var text = new char[8];
        // Flag 4 leaves the state of dead keys alone.
        int count = ToUnicode((uint)key, MapVirtualKey((uint)key, 0), state, text, text.Length, 4);
        return count != 0 && (count < 0 || !Char.IsControl(text[0]));
    }

    /// <summary>Turns an image into a mouse pointer. Free the handle with <see cref="DestroyIcon"/>.</summary>
    internal static IntPtr CreateCursor(Bitmap image, Point hotspot)
    {
        IntPtr icon = image.GetHicon();
        IconInfo info;
        GetIconInfo(icon, out info);
        try
        {
            info.IsIcon = false;
            info.HotspotX = hotspot.X;
            info.HotspotY = hotspot.Y;
            return CreateIconIndirect(ref info);
        }
        finally
        {
            DeleteObject(info.Mask);
            DeleteObject(info.Color);
            DestroyIcon(icon);
        }
    }

    internal static void SendWheel(int delta)
    {
        mouse_event(MouseEventWheel, 0, 0, delta, UIntPtr.Zero);
    }

    internal static void ActivateWindowAt(Point point)
    {
        IntPtr window = GetAncestor(WindowFromPoint(point), AncestorRoot);
        if (window != IntPtr.Zero) SetForegroundWindow(window);
    }

    internal static string DownloadsFolder()
    {
        var folder = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        IntPtr path;
        int result = SHGetKnownFolderPath(ref folder, 0x8000, IntPtr.Zero, out path);
        try
        {
            Marshal.ThrowExceptionForHR(result);
            return Marshal.PtrToStringUni(path);
        }
        finally
        {
            Marshal.FreeCoTaskMem(path);
        }
    }

    internal static void CopyDesktop(Graphics graphics, Rectangle desktop)
    {
        IntPtr source = GetDC(IntPtr.Zero);
        if (source == IntPtr.Zero) throw new Win32Exception();
        try
        {
            IntPtr target = graphics.GetHdc();
            try
            {
                if (!BitBlt(target, 0, 0, desktop.Width, desktop.Height, source, desktop.X, desktop.Y, SourceCopyWithLayers))
                    throw new Win32Exception();
            }
            finally
            {
                graphics.ReleaseHdc(target);
            }
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, source);
        }
    }

    /// <summary>Creates an image whose pixels are shared with a device context.</summary>
    internal static void CreateSurface(Size size, out IntPtr memory, out IntPtr bitmap, out IntPtr previous, out IntPtr bits)
    {
        // A negative height puts the first row at the top.
        var header = new BitmapHeader { Size = 40, Width = size.Width, Height = -size.Height, Planes = 1, BitCount = 32 };
        memory = CreateCompatibleDC(IntPtr.Zero);
        bitmap = CreateDIBSection(memory, ref header, 0, out bits, IntPtr.Zero, 0);
        if (bitmap == IntPtr.Zero)
        {
            int error = Marshal.GetLastWin32Error();
            DeleteDC(memory);
            throw new Win32Exception(error);
        }
        previous = SelectObject(memory, bitmap);
    }

    internal static void DeleteSurface(IntPtr memory, IntPtr bitmap, IntPtr previous)
    {
        SelectObject(memory, previous);
        DeleteObject(bitmap);
        DeleteDC(memory);
    }

    /// <summary>Shows a surface in a layered window. Windows only copies the changed part.</summary>
    internal static bool UpdateSurface(IntPtr window, IntPtr memory, Point position, Size size, Rectangle changed)
    {
        // Position, size, source position, blend function and changed rectangle, one after the other.
        IntPtr block = Marshal.AllocHGlobal(44);
        try
        {
            var values = new[] { position.X, position.Y, size.Width, size.Height, 0, 0, 0x01FF0000, changed.Left, changed.Top, changed.Right, changed.Bottom };
            Marshal.Copy(values, 0, block, values.Length);
            var info = new UpdateInfo
            {
                Size = Marshal.SizeOf(typeof(UpdateInfo)),
                Position = block,
                WindowSize = block + 8,
                Source = memory,
                SourcePosition = block + 16,
                Blend = block + 24,
                Flags = 2,
                Changed = block + 28
            };
            return UpdateLayeredWindowIndirect(window, ref info);
        }
        finally
        {
            Marshal.FreeHGlobal(block);
        }
    }

    /// <summary>Draws a window with soft, transparent edges.</summary>
    internal static void SetLayeredImage(IntPtr window, Bitmap image, Point position)
    {
        IntPtr screen = GetDC(IntPtr.Zero);
        IntPtr memory = CreateCompatibleDC(screen);
        IntPtr bitmap = IntPtr.Zero;
        IntPtr previous = IntPtr.Zero;
        try
        {
            bitmap = image.GetHbitmap(Color.FromArgb(0));
            previous = SelectObject(memory, bitmap);
            Size size = image.Size;
            Point origin = Point.Empty;
            var blend = new BlendFunction { SourceAlpha = 255, AlphaFormat = 1 };
            if (!UpdateLayeredWindow(window, screen, ref position, ref size, memory, ref origin, 0, ref blend, 2))
                throw new Win32Exception();
        }
        finally
        {
            if (previous != IntPtr.Zero) SelectObject(memory, previous);
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            DeleteDC(memory);
            ReleaseDC(IntPtr.Zero, screen);
        }
    }
}
