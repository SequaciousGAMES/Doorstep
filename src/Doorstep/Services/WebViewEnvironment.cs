using System.IO;
using Microsoft.Web.WebView2.Core;

namespace Doorstep.Services;

/// <summary>The one browser environment, and so the one Ring sign-in, that every window shares. Use this from the UI thread.</summary>
internal static class WebViewEnvironment
{
    private static Task<CoreWebView2Environment>? _environment;

    public static Task<CoreWebView2Environment> GetAsync()
    {
        // A failed attempt is not kept, so that the next caller tries again.
        if (_environment is null or { IsFaulted: true } or { IsCanceled: true })
            _environment = CreateAsync();

        return _environment;
    }

    /// <summary>Drops the environment after its browser process has ended.</summary>
    public static void Reset() => _environment = null;

    private static async Task<CoreWebView2Environment> CreateAsync()
    {
        var folder = Path.Combine(StatusLog.Folder, "WebView2");
        Directory.CreateDirectory(folder);
        var environment = await CoreWebView2Environment.CreateAsync(
            browserExecutableFolder: null,
            userDataFolder: folder);
        StatusLog.Write("webview runtime " + environment.BrowserVersionString);
        return environment;
    }
}
