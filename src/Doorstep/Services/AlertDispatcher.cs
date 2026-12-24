namespace Doorstep.Services;

/// <summary>Turns a notification raised by the Ring page into a Windows notification.</summary>
internal static class AlertDispatcher
{
    private static readonly RepeatFilter Repeats = new(TimeSpan.FromSeconds(20));

    // Markers of a leaked credential. Plain words such as "password" are left alone,
    // because Ring sends real alerts that use them.
    private static readonly string[] CredentialMarkers =
        ["access_token", "refresh_token", "set-cookie", "authorization:"];

    /// <summary>Shows the alert unless it repeats a recent one. Call this from the UI thread.</summary>
    public static void Raise(string? title, string? body, string id)
    {
        title = DisplayText.SingleLine(title, 120);
        body = DisplayText.SingleLine(body, 240);
        if (title.Length == 0)
            title = "Ring";

        if (ContainsCredential(title) || ContainsCredential(body))
        {
            StatusLog.Write("alert withheld: it looked like it held a credential");
            return;
        }

        if (Repeats.IsRepeat(title, body, DateTimeOffset.UtcNow))
        {
            StatusLog.Write("alert skipped: repeat");
            return;
        }

        ToastService.Show(title, body, id);
    }

    internal static bool ContainsCredential(string value) =>
        CredentialMarkers.Any(marker => value.Contains(marker, StringComparison.OrdinalIgnoreCase));
}
