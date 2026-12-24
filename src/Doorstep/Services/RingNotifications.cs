using System.Security.Cryptography;
using System.Text;
using Microsoft.Web.WebView2.Core;

namespace Doorstep.Services;

/// <summary>Shows the page's notifications as Windows ones, and reports back to the page when one is clicked.</summary>
internal sealed class RingNotifications
{
    private const string IdPrefix = "web:";
    private const int MaxIdLength = 64;
    private const int MaxKept = 50;

    private readonly OrderedDictionary<string, CoreWebView2Notification> _notifications = [];
    private int _untagged;

    public void OnReceived(object? sender, CoreWebView2NotificationReceivedEventArgs e)
    {
        if (!RingNavigation.IsAllowed(e.SenderOrigin))
            return;

        e.Handled = true;
        var notification = e.Notification;

        // The page replaces a notification by reusing its tag. One without a tag stands alone.
        var id = string.IsNullOrWhiteSpace(notification.Tag)
            ? $"{IdPrefix}untagged {++_untagged}"
            : CreateId(notification.Tag);
        Keep(id, notification);
        AlertDispatcher.Raise(notification.Title, notification.Body, id);
        Report("shown", notification.ReportShown);
    }

    public void ReportClicked(string id)
    {
        if (_notifications.TryGetValue(id, out var notification))
            Report("click", notification.ReportClicked);
    }

    /// <summary>Builds the ID that ties a Windows notification to a page tag. Windows allows 64 characters.</summary>
    internal static string CreateId(string tag)
    {
        var id = IdPrefix + tag;
        if (id.Length <= MaxIdLength)
            return id;

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tag)));
        return IdPrefix + hash[..(MaxIdLength - IdPrefix.Length)];
    }

    private void Keep(string id, CoreWebView2Notification notification)
    {
        _notifications.Remove(id);
        if (_notifications.Count == MaxKept)
            _notifications.RemoveAt(0);

        _notifications.Add(id, notification);
        notification.CloseRequested += (_, _) =>
        {
            if (_notifications.TryGetValue(id, out var current) && ReferenceEquals(current, notification))
                _notifications.Remove(id);
        };
    }

    private static void Report(string what, Action report)
    {
        try
        {
            report();
        }
        catch (Exception ex)
        {
            StatusLog.Write($"notification {what} report failed: {ex.Message}");
        }
    }
}
