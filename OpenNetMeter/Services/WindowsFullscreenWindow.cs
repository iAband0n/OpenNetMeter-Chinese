using System;
using System.Runtime.InteropServices;
using Avalonia;

namespace OpenNetMeter.Services;

internal static class WindowsFullscreenWindow
{
    public static bool CoversScreen(PixelRect screen)
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || window == GetDesktopWindow() || window == GetShellWindow() ||
            GetWindowThreadProcessId(window, out var processId) == 0 || processId == Environment.ProcessId ||
            !GetClientRect(window, out var bounds))
        {
            return false;
        }

        var topLeft = new Point { X = bounds.Left, Y = bounds.Top };
        var bottomRight = new Point { X = bounds.Right, Y = bounds.Bottom };
        if (!ClientToScreen(window, ref topLeft) || !ClientToScreen(window, ref bottomRight))
            return false;

        return CoversBounds(new PixelRect(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y), screen);
    }

    internal static bool CoversBounds(PixelRect window, PixelRect screen)
    {
        const int tolerance = 1;
        return window.X <= screen.X + tolerance && window.Y <= screen.Y + tolerance &&
               window.Right >= screen.Right - tolerance && window.Bottom >= screen.Bottom - tolerance;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(IntPtr window, out Rect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(IntPtr window, ref Point point);
}
