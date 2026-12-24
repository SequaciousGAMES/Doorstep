using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Doorstep.Services;

internal readonly record struct NavigationFailure(CoreWebView2WebErrorStatus Status, bool WillRetry);

/// <summary>Keeps one browser view on the Ring site.</summary>
internal sealed class RingBrowser : IDisposable
{
    private static readonly string[] NotificationOrigins =
        ["https://account.ring.com", "https://ring.com", "https://www.ring.com"];

    private readonly WebView2 _webView;
    private readonly DispatcherTimer _retryTimer = new();
    private readonly RetryBackoff _retryDelays = new(TimeSpan.FromSeconds(15), TimeSpan.FromMinutes(5));
    private PageAppearance? _appearance;
    private bool _pageProcessLost;
    private bool _stopped;

    public RingBrowser(WebView2 webView)
    {
        _webView = webView;
        _retryTimer.Tick += (_, _) => Retry();
    }

    /// <summary>Raised when the site has answered, even if its answer was an error page of its own.</summary>
    public event EventHandler? PageShown;

    /// <summary>Raised when a page could not be reached at all.</summary>
    public event EventHandler<NavigationFailure>? NavigationFailed;

    /// <summary>Raised when the page asks for its window to be closed.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Raised when the browser process ended. This browser can't be used after that.</summary>
    public event EventHandler? Stopped;

    /// <summary>Whether to load a failed page again without being asked.</summary>
    public bool RetriesFailedPages { get; init; }

    public RingNotifications Notifications { get; } = new();

    // The control throws from this property once its browser process has ended.
    public CoreWebView2? Core => _stopped ? null : _webView.CoreWebView2;

    public async Task InitializeAsync(string? startUrl, CoreWebView2Environment environment)
    {
        await _webView.EnsureCoreWebView2Async(environment);
        var core = _webView.CoreWebView2;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsWebMessageEnabled = false;

        // Watched from the start, so that a crash during the steps below is not missed.
        core.ProcessFailed += OnProcessFailed;
        await AllowNotificationsAsync(core.Profile);
        _appearance = new PageAppearance(_webView, core);
        await _appearance.ApplyAsync(reload: false);

        core.NavigationStarting += OnNavigationStarting;
        core.NavigationCompleted += OnNavigationCompleted;
        core.NewWindowRequested += OnNewWindowRequested;
        core.WindowCloseRequested += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        core.PermissionRequested += OnPermissionRequested;
        core.NotificationReceived += Notifications.OnReceived;

        if (startUrl != null)
            core.Navigate(startUrl);
    }

    /// <summary>Goes to the dashboard, unless the account site is already open.</summary>
    public void ShowDashboard()
    {
        if (Core is { } core && !RingNavigation.IsAccountSite(core.Source))
            core.Navigate(RingNavigation.DashboardUrl);
    }

    public void Reload()
    {
        _pageProcessLost = false;
        Core?.Reload();
    }

    public void ApplyAppearance()
    {
        if (!_stopped)
            _ = _appearance?.ApplyAsync(reload: true);
    }

    public void Dispose()
    {
        _retryTimer.Stop();
        _webView.Dispose();
    }

    private static async Task AllowNotificationsAsync(CoreWebView2Profile profile)
    {
        foreach (var origin in NotificationOrigins)
        {
            try
            {
                await profile.SetPermissionStateAsync(
                    CoreWebView2PermissionKind.Notifications,
                    origin,
                    CoreWebView2PermissionState.Allow);
            }
            catch (Exception ex)
            {
                StatusLog.Write($"notification permission failed for {origin}: {ex.Message}");
            }
        }
    }

    private static void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (RingNavigation.IsAllowed(e.Uri))
            return;

        e.Cancel = true;
        StatusLog.Write("blocked navigation host=" + RingNavigation.HostOf(e.Uri));
        RingNavigation.OpenExternal(e.Uri);
    }

    private static async void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        // Handled in every case, so that the browser never opens a window of its own.
        e.Handled = true;
        if (!string.IsNullOrWhiteSpace(e.Uri) && !RingNavigation.IsAllowed(e.Uri))
        {
            RingNavigation.OpenExternal(e.Uri);
            return;
        }

        var deferral = e.GetDeferral();
        PopupWindow? popup = null;
        try
        {
            popup = new PopupWindow();
            await popup.InitializeAsync();
            e.NewWindow = popup.Core;
        }
        catch (Exception ex)
        {
            StatusLog.Write("popup failed: " + ex.Message);
            popup?.Close();
        }
        finally
        {
            deferral.Complete();
        }
    }

    private static void OnPermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
    {
        if (e.PermissionKind == CoreWebView2PermissionKind.Notifications
            && RingNavigation.IsRingHost(RingNavigation.HostOf(e.Uri)))
        {
            e.State = CoreWebView2PermissionState.Allow;
        }
    }

    private async void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        var page = RingNavigation.Describe(Core?.Source);

        // An answer from the site counts as shown whatever its status, because a check
        // that the visitor has to pass can arrive as an error.
        if (e.IsSuccess || e.HttpStatusCode != 0)
        {
            StatusLog.Write($"navigation ok {page} http={e.HttpStatusCode}");
            if (!_pageProcessLost)
            {
                _retryTimer.Stop();
                _retryDelays.Reset();
            }

            if (_appearance != null)
                await _appearance.HoldAsync();
            PageShown?.Invoke(this, EventArgs.Empty);
            return;
        }

        StatusLog.Write($"navigation failed {e.WebErrorStatus} {page}");
        if (e.WebErrorStatus is CoreWebView2WebErrorStatus.ConnectionAborted
            or CoreWebView2WebErrorStatus.OperationCanceled)
            return;

        var retry = RetriesFailedPages && RingNavigation.IsConnectionProblem(e.WebErrorStatus);
        if (retry)
            ScheduleRetry();
        NavigationFailed?.Invoke(this, new NavigationFailure(e.WebErrorStatus, retry));
    }

    private void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        StatusLog.Write($"webview process failed: {e.ProcessFailedKind} ({e.Reason})");
        if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
        {
            _stopped = true;
            _retryTimer.Stop();
            Stopped?.Invoke(this, EventArgs.Empty);
        }
        else if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited && RetriesFailedPages)
        {
            // The browser puts an error page here by itself. That page must not cancel the retry.
            _pageProcessLost = true;
            ScheduleRetry();
        }
    }

    private void ScheduleRetry()
    {
        if (_retryTimer.IsEnabled)
            return;

        _retryTimer.Interval = _retryDelays.Next();
        _retryTimer.Start();
        StatusLog.Write($"retry in {_retryTimer.Interval.TotalSeconds:0}s");
    }

    private void Retry()
    {
        _retryTimer.Stop();
        Reload();
    }
}
