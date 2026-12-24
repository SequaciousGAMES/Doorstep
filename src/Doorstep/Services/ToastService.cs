using System.Windows.Threading;
using Microsoft.Toolkit.Uwp.Notifications;

namespace Doorstep.Services;

/// <summary>Shows Windows notifications.</summary>
internal static class ToastService
{
    /// <summary>The argument that holds the ID the notification was shown with.</summary>
    public const string IdArgument = "tag";
    public const string InstallArgument = "install";
    public const string ReleasePageArgument = "update";

    /// <param name="title">The first line.</param>
    /// <param name="body">The text under it.</param>
    /// <param name="id">Up to 64 characters. A notification with the same ID is replaced.</param>
    /// <param name="releasePage">Adds a button that opens this release page.</param>
    /// <param name="offerInstall">Adds a button that installs the update.</param>
    public static void Show(
        string title, string body, string id, string? releasePage = null, bool offerInstall = false)
    {
        var thread = new Thread(() =>
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
            {
                try
                {
                    ShowOnSta(title, body, id, releasePage, offerInstall);
                }
                finally
                {
                    frame.Continue = false;
                }
            });
            Dispatcher.PushFrame(frame);
            Dispatcher.CurrentDispatcher.InvokeShutdown();
        })
        {
            IsBackground = true,
            Name = "Doorstep.Toast"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public static void ShowTest() => Show(
        "Doorstep",
        "Notifications are coming from Doorstep, an unofficial app. Alerts can be missed.",
        "test");

    private static void ShowOnSta(
        string title, string body, string id, string? releasePage, bool offerInstall)
    {
        try
        {
            var builder = new ToastContentBuilder()
                .AddText(title)
                .AddArgument(IdArgument, id);
            if (body.Length > 0)
                builder.AddText(body);

            if (offerInstall)
            {
                builder.AddButton(new ToastButton()
                    .SetContent("Install update")
                    .AddArgument(InstallArgument));
            }

            if (releasePage != null)
            {
                builder.AddButton(new ToastButton()
                    .SetContent("View release")
                    .AddArgument(ReleasePageArgument, releasePage));
            }

            builder.Show(toast =>
            {
                toast.Group = "Doorstep";
                toast.Tag = id;
            });
            StatusLog.Write("toast shown: " + title);
        }
        catch (Exception ex)
        {
            StatusLog.Write("toast failed: " + ex.Message);
        }
    }
}
