#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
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

    private static readonly string[] BrowserProcesses =
    {
        "chrome", "chromium", "msedge", "firefox", "brave", "opera", "opera_gx", "vivaldi",
        "whale", "arc", "zen", "waterfox", "librewolf", "floorp", "thorium", "palemoon", "iexplore"
    };

    public static IntPtr FindForegroundApp(string[] registeredGames, out string appName, out AiScreenSource source)
    {
        appName = null;
        source = AiScreenSource.None;
        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out uint id) == 0)
            return IntPtr.Zero;

        try
        {
            using var self = Process.GetCurrentProcess();
            if (id == (uint)self.Id)
                return IntPtr.Zero;

            var windowClass = new StringBuilder(64);
            if (GetClassName(window, windowClass, windowClass.Capacity) == 0
                || windowClass.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
                return IntPtr.Zero;

            using var process = Process.GetProcessById((int)id);
            string processName = process.ProcessName;
            source = ClassifyApp(processName, registeredGames);
            appName = processName + ".exe";
            return window;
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

    internal static AiScreenSource ClassifyApp(string processName, string[] registeredGames)
    {
        if (Array.Exists(registeredGames, name => string.Equals(name, processName, StringComparison.OrdinalIgnoreCase)))
            return AiScreenSource.RegisteredGame;

        return Array.Exists(BrowserProcesses, name => string.Equals(name, processName, StringComparison.OrdinalIgnoreCase))
            ? AiScreenSource.Browser
            : AiScreenSource.OtherApp;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder className, int maxCount);
#endif
}
