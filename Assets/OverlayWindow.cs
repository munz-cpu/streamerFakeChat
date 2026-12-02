using UnityEngine;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
#endif

internal sealed class OverlayWindow
{
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    private const int Style = -16;
    private const int ExtendedStyle = -20;
    private const int Decorations = 0x00CF0000;
    private const int Popup = unchecked((int)0x80000000);
    private const int Layered = 0x00080000;
    private const uint ColorKey = 1;
    private const uint NoActivate = 0x0010;
    private const uint FrameChanged = 0x0020;
    private const int F4Key = 0x73;
    private const int F6Key = 0x75;
    private const int LeftMouseButton = 0x01;
    private const int RightMouseButton = 0x02;
    private const int SwapMouseButtons = 23;
    private static readonly IntPtr Topmost = new IntPtr(-1);
    private IntPtr handle;
    private float retryAt;

    public bool Attached => handle != IntPtr.Zero;

    public static bool SettingsChordHeld => GetAsyncKeyState(F4Key) < 0 && GetAsyncKeyState(F6Key) < 0;
    public static bool PrimaryButtonHeld =>
        GetAsyncKeyState(GetSystemMetrics(SwapMouseButtons) != 0 ? RightMouseButton : LeftMouseButton) < 0;

    public bool TryGetPointerPosition(out Vector2 position)
    {
        position = default;
        if (!Attached || !GetCursorPos(out Point point) || !ScreenToClient(handle, ref point))
            return false;

        position = new Vector2(point.X, Screen.height - 1 - point.Y);
        return true;
    }

    public bool TryAttach()
    {
        bool isWindowed = Screen.fullScreenMode == FullScreenMode.Windowed;
        if (!isWindowed)
            handle = IntPtr.Zero;

        float now = Time.realtimeSinceStartup;
        if (Attached || now < retryAt)
            return false;

        retryAt = now + 0.5f;
        if (!isWindowed)
        {
            // Windows transparency uses a layered window. Cover the monitor after Unity returns to windowed mode.
            Screen.fullScreenMode = FullScreenMode.Windowed;
            return false;
        }

        using (var process = System.Diagnostics.Process.GetCurrentProcess())
            handle = process.MainWindowHandle;

        if (!Attached)
            return false;

        SetWindowLong(handle, Style, (GetWindowLong(handle, Style) & ~Decorations) | Popup);
        RectInt bounds = MonitorBounds();
        if (SetWindowPos(handle, Topmost, bounds.x, bounds.y, bounds.width, bounds.height, NoActivate | FrameChanged))
            return true;

        handle = IntPtr.Zero;
        return false;
    }

    public bool SetTransparency(bool enabled)
    {
        if (!Attached)
            return false;

        int current = GetWindowLong(handle, ExtendedStyle);
        SetWindowLong(handle, ExtendedStyle, enabled ? current | Layered : current & ~Layered);
        if (!enabled)
            return false;

        if (SetLayeredWindowAttributes(handle, 0, 255, ColorKey))
            return true;

        SetWindowLong(handle, ExtendedStyle, current & ~Layered);
        Debug.LogWarning("Could not enable Windows window transparency.");
        return false;
    }

    private RectInt MonitorBounds()
    {
        var monitor = MonitorFromWindow(handle, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (GetMonitorInfo(monitor, ref info))
            return new RectInt(info.Monitor.Left, info.Monitor.Top,
                info.Monitor.Right - info.Monitor.Left, info.Monitor.Bottom - info.Monitor.Top);

        return new RectInt(0, 0, Display.main.systemWidth, Display.main.systemHeight);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor, Work;
        public uint Flags;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y,
        int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(IntPtr hwnd, ref Point point);
#else
    public bool Attached => false;
    public bool TryAttach() => false;
    public bool SetTransparency(bool enabled) => false;
#endif
}
