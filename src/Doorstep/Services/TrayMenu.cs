namespace Doorstep.Services;

internal enum TrayCommand
{
    None = 0,
    Show = 1,
    Reload = 2,
    Test = 3,
    Startup = 4,
    Check = 5,
    CheckAtStartup = 6,
    Install = 7,
    AppearanceSystem = 10,
    AppearanceLight = 11,
    AppearanceDark = 12,
    Quit = 99
}

/// <summary>The menu on the notification area icon.</summary>
internal static class TrayMenu
{
    private const uint StringItem = 0x0000;
    private const uint CheckedItem = 0x0008;
    private const uint PopupItem = 0x0010;
    private const uint SeparatorItem = 0x0800;
    private const uint RightButton = 0x0002;
    private const uint ReturnCommand = 0x0100;

    /// <summary>Shows the menu at the pointer, and waits until something is chosen or the menu is dismissed.</summary>
    public static TrayCommand Show(
        IntPtr owner, AppearanceMode appearance, bool startWithWindows, bool checkAtStartup, bool updateAvailable)
    {
        if (owner == IntPtr.Zero || !NativeMethods.GetCursorPos(out var point))
        {
            StatusLog.Write("tray menu skipped");
            return TrayCommand.None;
        }

        // Destroying the menu also destroys the submenu that is attached to it.
        var menu = NativeMethods.CreatePopupMenu();
        try
        {
            var themes = NativeMethods.CreatePopupMenu();
            Append(themes, TrayCommand.AppearanceSystem, "System", appearance == AppearanceMode.System);
            Append(themes, TrayCommand.AppearanceLight, "Light", appearance == AppearanceMode.Light);
            Append(themes, TrayCommand.AppearanceDark, "Dark", appearance == AppearanceMode.Dark);

            Append(menu, TrayCommand.Show, "Show");
            Append(menu, TrayCommand.Reload, "Reload");
            Append(menu, TrayCommand.Test, "Send test notification");
            Append(menu, TrayCommand.Startup, "Start with Windows", startWithWindows);
            Append(menu, TrayCommand.Check, "Check for updates");
            if (updateAvailable)
                Append(menu, TrayCommand.Install, "Install update");
            Append(menu, TrayCommand.CheckAtStartup, "Check for updates at startup", checkAtStartup);
            NativeMethods.AppendMenu(menu, PopupItem, (UIntPtr)themes, "Appearance");
            NativeMethods.AppendMenu(menu, SeparatorItem, UIntPtr.Zero, null);
            Append(menu, TrayCommand.Quit, "Quit");

            // Windows only closes the menu on an outside click while its owner is in front,
            // and it needs the empty message afterward.
            MakeForeground(owner);
            var selected = NativeMethods.TrackPopupMenuEx(
                menu, ReturnCommand | RightButton, point.X, point.Y, owner, IntPtr.Zero);
            NativeMethods.PostMessage(owner, 0, IntPtr.Zero, IntPtr.Zero);
            return (TrayCommand)selected;
        }
        finally
        {
            NativeMethods.DestroyMenu(menu);
        }
    }

    private static void Append(IntPtr menu, TrayCommand command, string text, bool isChecked = false) =>
        NativeMethods.AppendMenu(menu, StringItem | (isChecked ? CheckedItem : 0), (UIntPtr)(uint)command, text);

    private static void MakeForeground(IntPtr owner)
    {
        var foreground = NativeMethods.GetForegroundWindow();
        var foregroundThread = NativeMethods.GetWindowThreadProcessId(foreground, out _);
        var currentThread = NativeMethods.GetCurrentThreadId();
        var attached = foregroundThread != 0
            && foregroundThread != currentThread
            && NativeMethods.AttachThreadInput(foregroundThread, currentThread, true);
        NativeMethods.SetForegroundWindow(owner);
        if (attached)
            NativeMethods.AttachThreadInput(foregroundThread, currentThread, false);
    }
}
