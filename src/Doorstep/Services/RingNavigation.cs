using System.Diagnostics;
using Microsoft.Web.WebView2.Core;

namespace Doorstep.Services;

/// <summary>Decides which addresses stay in Doorstep's window.</summary>
internal static class RingNavigation
{
    public const string DashboardUrl = "https://account.ring.com/account/dashboard";

    public static bool IsAllowed(string? uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed))
            return false;

        return parsed.Scheme == "about" || (IsHttp(parsed) && IsRingHost(parsed.Host));
    }

    public static bool IsRingHost(string host) =>
        host.Equals("ring.com", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".ring.com", StringComparison.OrdinalIgnoreCase);

    public static bool IsAccountSite(string? uri) =>
        HostOf(uri).Equals("account.ring.com", StringComparison.OrdinalIgnoreCase);

    public static string HostOf(string? uri) =>
        Uri.TryCreate(uri, UriKind.Absolute, out var parsed) ? parsed.Host : "";

    /// <summary>Describes an address for the log. The query is left out, because it can hold sign-in details.</summary>
    public static string Describe(string? uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed))
            return "";
        if (!IsHttp(parsed))
            return parsed.Scheme;

        return IsRingHost(parsed.Host) ? parsed.GetLeftPart(UriPartial.Path) : parsed.Host;
    }

    /// <summary>Whether a failure can clear up without anyone doing something about it.</summary>
    public static bool IsConnectionProblem(CoreWebView2WebErrorStatus status) => status
        is CoreWebView2WebErrorStatus.Unknown
        or CoreWebView2WebErrorStatus.UnexpectedError
        or CoreWebView2WebErrorStatus.HostNameNotResolved
        or CoreWebView2WebErrorStatus.ServerUnreachable
        or CoreWebView2WebErrorStatus.CannotConnect
        or CoreWebView2WebErrorStatus.ConnectionReset
        or CoreWebView2WebErrorStatus.Disconnected
        or CoreWebView2WebErrorStatus.Timeout;

    /// <summary>Opens a web address in the default browser. Any other kind of address is ignored.</summary>
    public static void OpenExternal(string uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || !IsHttp(parsed))
            return;

        try
        {
            using var browser = Process.Start(new ProcessStartInfo(parsed.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusLog.Write($"external open failed for {parsed.Host}: {ex.Message}");
        }
    }

    private static bool IsHttp(Uri uri) => uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp;
}
