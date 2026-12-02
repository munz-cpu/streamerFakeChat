#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
#endif

internal static class ChatGameActivity
{
    public enum State { Closed, Background, Foreground }

    public static State Read(string[] processNames)
    {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        IntPtr foreground = GetForegroundWindow();
        GetWindowThreadProcessId(foreground, out uint foregroundId);
        bool running = false;
        foreach (string name in processNames)
        {
            bool focused = false;
            foreach (Process process in Process.GetProcessesByName(name))
            {
                using (process)
                {
                    running = true;
                    focused |= (uint)process.Id == foregroundId;
                }
            }
            if (focused)
                return State.Foreground;
        }
        return running ? State.Background : State.Closed;
#else
        return State.Closed;
#endif
    }

#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
    public static bool IsForeground(IntPtr window) => window != IntPtr.Zero && GetForegroundWindow() == window;

    public static IntPtr FindForegroundGame(string[] processNames, out string gameName)
    {
        gameName = null;
        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out uint id) == 0)
            return IntPtr.Zero;

        try
        {
            using var process = Process.GetProcessById((int)id);
            string processName = process.ProcessName;
            foreach (string name in processNames)
            {
                if (string.Equals(processName, name, StringComparison.OrdinalIgnoreCase))
                {
                    using var self = Process.GetCurrentProcess();
                    if (process.Id == self.Id)
                        return IntPtr.Zero;
                    gameName = processName + ".exe";
                    return window;
                }
            }
        }
        catch (ArgumentException)
        {
            // The foreground process can exit while its window is being checked.
        }
        catch (InvalidOperationException)
        {
            // The process can exit after GetProcessById succeeds.
        }
        return IntPtr.Zero;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
#endif
}
