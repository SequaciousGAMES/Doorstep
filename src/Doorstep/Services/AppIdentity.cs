using Microsoft.Toolkit.Uwp.Notifications;

namespace Doorstep.Services;

/// <summary>The identity that Windows uses for Doorstep's notifications, shortcut, and taskbar button.</summary>
internal static class AppIdentity
{
    /// <summary>The installer's shortcut carries the same ID.</summary>
    public const string AppUserModelId = "Local.Doorstep";

    public static string ExecutablePath => Environment.ProcessPath ?? "";

    public static void SetProcessId()
    {
        var result = NativeMethods.SetCurrentProcessExplicitAppUserModelID(AppUserModelId);
        if (result != 0)
            StatusLog.Write($"app ID failed: 0x{result:X8}");
    }

    public static void Register()
    {
        try
        {
            ToastNotificationManagerCompat.OnActivated += args => ActivationRouter.Enqueue(args.Argument);
        }
        catch (Exception ex)
        {
            StatusLog.Write("toast registration failed: " + ex.Message);
        }

        try
        {
            ShortcutInstaller.Write(ExecutablePath);
        }
        catch (Exception ex)
        {
            StatusLog.Write("shortcut failed: " + ex.Message);
        }
    }
}
