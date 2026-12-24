using System.Runtime.InteropServices;

namespace Doorstep.Services;

/// <summary>Every Windows function that Doorstep calls directly.</summary>
internal static class NativeMethods
{
    private const int ExtendedStyle = -20;
    private const long ToolWindowStyle = 0x00000080;
    private const long AppWindowStyle = 0x00040000;

    private const int Hide = 0;
    private const int ShowWithoutActivating = 8;

    private const uint NoSize = 0x0001;
    private const uint NoMove = 0x0002;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;
    private const uint FrameChanged = 0x0020;

    private const int UseImmersiveDarkModeBefore20H1 = 19;
    private const int UseImmersiveDarkMode = 20;
    private const int BorderColor = 34;
    private const int CaptionColor = 35;
    private const int TextColor = 36;

    /// <summary>Switches a window between having a taskbar button and being left out of the taskbar and Alt+Tab.</summary>
    public static void SetToolWindow(IntPtr window, bool tool)
    {
        // The taskbar only learns about a window that is shown as a normal one. Without this,
        // a window that started out as a tool window would never get a button.
        var showAgain = !tool && IsWindowVisible(window);
        if (showAgain)
            ShowWindow(window, Hide);

        var style = GetWindowLongPtr(window, ExtendedStyle).ToInt64();
        style = tool
            ? (style | ToolWindowStyle) & ~AppWindowStyle
            : (style & ~ToolWindowStyle) | AppWindowStyle;
        SetWindowLongPtr(window, ExtendedStyle, new IntPtr(style));
        SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0, NoSize | NoMove | NoZOrder | FrameChanged);
        if (showAgain)
            ShowWindow(window, ShowWithoutActivating);
    }

    /// <summary>Colors the title bar. Windows 10 ignores the attributes that it does not know.</summary>
    public static void SetTitleBar(IntPtr window, bool dark, int background, int foreground)
    {
        SetAttribute(window, UseImmersiveDarkModeBefore20H1, dark ? 1 : 0);
        SetAttribute(window, UseImmersiveDarkMode, dark ? 1 : 0);
        SetAttribute(window, CaptionColor, background);
        SetAttribute(window, BorderColor, background);
        SetAttribute(window, TextColor, foreground);
        SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0, NoSize | NoMove | NoZOrder | NoActivate | FrameChanged);
    }

    private static void SetAttribute(IntPtr window, int attribute, int value) =>
        _ = DwmSetWindowAttribute(window, attribute, ref value, sizeof(int));

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    // The Ptr functions exist only in 64-bit Windows, which is all that Doorstep is built for.
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(
        IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    public static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool AppendMenu(IntPtr menu, uint flags, UIntPtr id, string? text);

    [DllImport("user32.dll")]
    public static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    public static extern int TrackPopupMenuEx(
        IntPtr menu, uint flags, int x, int y, IntPtr owner, IntPtr parameters);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    public static extern bool AttachThreadInput(uint sourceThread, uint targetThread, bool attach);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();
}
