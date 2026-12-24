using System;
using System.Runtime.InteropServices;
using Godot;

namespace ChristmasTree;

/// <summary>
/// Keeps the window of an automated run (screenshots, windowed tests) out of the user's way: on a screen other than
/// the main one when there is one (otherwise outside of the screens), unfocusable and mouse-passthrough (it never takes
/// the cursor or the keyboard), and the window that had the focus gets it back (Windows activates a new window before
/// any script runs; tools/run_in_background.py blocks most of that, this catches the rest).
/// The user argument --window=offscreen always puts it outside of the screens, --window=normal leaves it alone.
/// While <see cref="Active"/>, the program must not capture the mouse, warp it or grab the focus.
/// </summary>
public static class SessionWindow
{
    public static bool Active { get; private set; }
    private static IntPtr _self = IntPtr.Zero;

    /// <summary>The value of --window= among the user arguments (after "--"), null when absent.</summary>
    public static string ModeArg()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--window=")) return arg[9..];
        return null;
    }

    public static void Place(Window root, string mode = null)
    {
        mode ??= ModeArg();
        if (DisplayServer.GetName() == "headless" || mode == "normal") return;
        Active = true;
        if (OperatingSystem.IsWindows()) _self = (IntPtr)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true);
        root.Unfocusable = true;
        root.MousePassthrough = true;
        var size = DisplayServer.WindowGetSize();
        int screen = mode == "offscreen" ? -1 : OtherScreen();
        if (screen >= 0)
        {
            var origin = DisplayServer.ScreenGetPosition(screen);
            var free = DisplayServer.ScreenGetSize(screen) - size;
            DisplayServer.WindowSetPosition(origin + new Vector2I(Math.Max(free.X / 2, 0), Math.Max(free.Y / 2, 0)));
        }
        else
        {
            int left = 0;
            for (int i = 0; i < DisplayServer.GetScreenCount(); i++) left = Math.Min(left, DisplayServer.ScreenGetPosition(i).X);
            DisplayServer.WindowSetPosition(new Vector2I(left - size.X - 20000, 0));
        }
        GiveFocusBack();
        // the window can take the focus again when it is first shown: check again a few frames later
        var tree = root.GetTree();
        int frames = 0;
        Action tick = null;
        tick = () =>
        {
            frames++;
            if (frames == 2 || frames == 10) GiveFocusBack();
            if (frames >= 10) tree.ProcessFrame -= tick;
        };
        tree.ProcessFrame += tick;
    }

    // the first screen that is not the main one, -1 if there is none
    private static int OtherScreen()
    {
        int primary = DisplayServer.GetPrimaryScreen();
        for (int i = 0; i < DisplayServer.GetScreenCount(); i++) if (i != primary) return i;
        return -1;
    }

    /// <summary>
    /// If our window has the focus, gives it to the window below it (the one that had it): the first application window
    /// of another program (visible, not minimized, titled, unowned, with a caption, not a tool window, not cloaked).
    /// </summary>
    public static void GiveFocusBack()
    {
        if (!OperatingSystem.IsWindows() || _self == IntPtr.Zero || GetForegroundWindow() != _self) return;
        GetWindowThreadProcessId(_self, out var ours);
        for (var w = GetWindow(_self, GW_HWNDNEXT); w != IntPtr.Zero; w = GetWindow(w, GW_HWNDNEXT))
        {
            if (!IsWindowVisible(w) || IsIconic(w) || GetWindowTextLength(w) == 0 || GetWindow(w, GW_OWNER) != IntPtr.Zero) continue;
            GetWindowThreadProcessId(w, out var pid);
            if (pid == ours) continue;
            if ((GetWindowLongPtr(w, GWL_STYLE).ToInt64() & WS_CAPTION) != WS_CAPTION) continue;
            if ((GetWindowLongPtr(w, GWL_EXSTYLE).ToInt64() & (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) != 0) continue;
            if (DwmGetWindowAttribute(w, DWMWA_CLOAKED, out var cloaked, sizeof(int)) == 0 && cloaked != 0) continue;
            SetForegroundWindow(w);
            return;
        }
    }

    private const uint GW_HWNDNEXT = 2, GW_OWNER = 4;
    private const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    private const long WS_CAPTION = 0xC00000, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000;
    private const int DWMWA_CLOAKED = 14;

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int size);
}
