using System.IO;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Doorstep.Services;

/// <summary>Applies the chosen appearance to one browser view.</summary>
internal sealed class PageAppearance(WebView2 webView, CoreWebView2 core)
{
    private const string LightPageMedia =
        """{"features":[{"name":"prefers-color-scheme","value":"light"}]}""";

    private static readonly string FilterScript = ReadFilterScript();

    private int _generation;
    private string? _filterScriptId;

    public async Task ApplyAsync(bool reload)
    {
        // A newer call takes over from one that is still waiting on the browser.
        var generation = ++_generation;
        var dark = AppearanceSettings.IsDark;

        try
        {
            // Menus follow the chosen appearance. The page itself stays on the
            // light scheme, because the filter darkens that rendering and a dark
            // page would be inverted back toward light.
            core.Profile.PreferredColorScheme = dark
                ? CoreWebView2PreferredColorScheme.Dark
                : CoreWebView2PreferredColorScheme.Light;
            webView.DefaultBackgroundColor = WindowTheme.PageColor;
            await UseLightPageAsync();
            if (generation != _generation)
                return;

            if (!dark)
            {
                RemoveFilter();
            }
            else if (_filterScriptId == null)
            {
                var id = await core.AddScriptToExecuteOnDocumentCreatedAsync(FilterScript);
                if (generation != _generation)
                {
                    core.RemoveScriptToExecuteOnDocumentCreated(id);
                    return;
                }

                _filterScriptId = id;
            }

            StatusLog.Write(dark ? "page appearance dark" : "page appearance light");
            if (reload)
                core.Reload();
        }
        catch (Exception ex)
        {
            StatusLog.Write("appearance apply failed: " + ex.Message);
        }
    }

    /// <summary>Repeats the dark appearance on a finished page, in case the page came up without it.</summary>
    public async Task HoldAsync()
    {
        if (_filterScriptId == null)
            return;

        try
        {
            await UseLightPageAsync();
            await core.ExecuteScriptAsync(FilterScript);
        }
        catch (Exception ex)
        {
            StatusLog.Write("appearance hold failed: " + ex.Message);
        }
    }

    private Task<string> UseLightPageAsync() =>
        core.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia", LightPageMedia);

    private void RemoveFilter()
    {
        if (_filterScriptId == null)
            return;

        core.RemoveScriptToExecuteOnDocumentCreated(_filterScriptId);
        _filterScriptId = null;
    }

    private static string ReadFilterScript()
    {
        const string name = "appearance-filter.js";
        using var stream = typeof(PageAppearance).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException(name + " is missing from the build.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
