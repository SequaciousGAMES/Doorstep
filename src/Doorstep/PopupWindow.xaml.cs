using System.Windows;
using Doorstep.Services;
using Microsoft.Web.WebView2.Core;

namespace Doorstep;

public partial class PopupWindow : Window
{
    private readonly RingBrowser _browser;

    public PopupWindow()
    {
        InitializeComponent();
        WindowPlacement.FitToScreen(this);
        WindowTheme.Apply(this);
        _browser = new RingBrowser(WebView);
        _browser.CloseRequested += (_, _) => Close();
        _browser.Stopped += (_, _) => Dispatcher.BeginInvoke(Close);
    }

    public CoreWebView2? Core => _browser.Core;

    public async Task InitializeAsync()
    {
        // The browser view can only be created inside a window that is on screen.
        var loaded = new TaskCompletionSource();
        Loaded += (_, _) => loaded.TrySetResult();
        Show();
        await loaded.Task;

        await _browser.InitializeAsync(startUrl: null, await WebViewEnvironment.GetAsync());
        Activate();
    }

    public void ApplyAppearance()
    {
        WindowTheme.Apply(this);
        _browser.ApplyAppearance();
    }

    protected override void OnClosed(EventArgs e)
    {
        _browser.Dispose();
        base.OnClosed(e);
    }
}
