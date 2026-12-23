using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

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

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref Point position, ref Size size, IntPtr source, ref Point sourcePosition, int key, ref BlendFunction blend, int flags);

    internal static bool ExcludeFromCapture(IntPtr window)
    {
        // WDA_EXCLUDEFROMCAPTURE gibt es ab Windows 10 Version 2004.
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

    /// <summary>Physischer Zustand der primären Maustaste, auch bei vertauschten Tasten.</summary>
    internal static bool IsPrimaryButtonDown()
    {
        return IsKeyDown(GetSystemMetrics(SwapButtonMetric) != 0 ? 0x02 : 0x01);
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

    /// <summary>Zeichnet ein Fenster mit weichen, transparenten Kanten.</summary>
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
