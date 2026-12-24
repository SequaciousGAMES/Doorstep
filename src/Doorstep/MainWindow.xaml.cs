using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Doorstep.Services;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using Microsoft.Toolkit.Uwp.Notifications;
using Microsoft.Web.WebView2.Wpf;

namespace Doorstep;

public partial class MainWindow : Window
{
    // Parking moves the window off every screen instead of hiding it, so the Ring
    // page keeps running and can still raise notifications.
    private const double ParkedPosition = -32000;

    private const string LoadingMessage = "Loading the Ring dashboard…";

    private static readonly TimeSpan BrowserRestartDelay = TimeSpan.FromSeconds(5);

    private readonly Size _defaultSize;
    private readonly TaskbarIcon _tray;
    private WebView2? _webView;
    private RingBrowser? _browser;
    private Rect _restoreBounds = Rect.Empty;
    private bool _maximized;
    private bool _parked;
    private bool _allowExit;
    private bool _browserStarting;
    private bool _trayMenuOpen;

    public MainWindow()
    {
        InitializeComponent();
        WindowPlacement.FitToScreen(this);
        _defaultSize = new Size(Width, Height);
        _tray = BuildTray();
        LoadingText.Text = LoadingMessage;
        WindowTheme.Apply(this);
        AppearanceSettings.Changed += OnAppearanceChanged;
    }

    public void StartInTray()
    {
        _parked = true;
        ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = ParkedPosition;
        Top = ParkedPosition;
    }

    public void StartShell()
    {
        ShowTrayIcon();
        QueueBrowserStart(TimeSpan.Zero);
        if (UpdateSettings.CheckAtStartup)
            UpdateChecker.Check(announce: false);
    }

    public void BringToFront()
    {
        if (_allowExit)
            return;

        if (_parked)
            Unpark();
        else if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;

        Activate();
        Topmost = true;
        Topmost = false;
    }

    public void OpenFromToast(string? arguments)
    {
        var parsed = ToastArguments.Parse(arguments);
        if (parsed.Contains(ToastService.InstallArgument))
        {
            UpdateChecker.Install();
            return;
        }

        if (parsed.TryGetValue(ToastService.ReleasePageArgument, out string page))
        {
            if (GitHubRelease.IsReleasePage(page))
                RingNavigation.OpenExternal(page);
            return;
        }

        BringToFront();
        if (parsed.TryGetValue(ToastService.IdArgument, out string id))
            _browser?.Notifications.ReportClicked(id);
        _browser?.ShowDashboard();
    }

    /// <summary>Lets the window close for real. Until then, closing it parks it in the notification area.</summary>
    public void AllowExit() => _allowExit = true;

    public void Quit()
    {
        AllowExit();
        foreach (var popup in OpenPopups())
            popup.Close();

        Close();
        Application.Current.Shutdown();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (_parked)
            SetToolWindow(true);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (_allowExit || _parked)
            return;

        if (WindowState == WindowState.Minimized)
            Park();
        else
            _maximized = WindowState == WindowState.Maximized;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_allowExit)
        {
            AppearanceSettings.Changed -= OnAppearanceChanged;
            _tray.Dispose();
            _browser?.Dispose();
            return;
        }

        e.Cancel = true;
        Park();
    }

    private static List<PopupWindow> OpenPopups() =>
        Application.Current.Windows.OfType<PopupWindow>().ToList();

    private void QueueBrowserStart(TimeSpan delay)
    {
        if (_browserStarting)
            return;

        _browserStarting = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, () => _ = StartBrowserAsync(delay));
    }

    private async Task StartBrowserAsync(TimeSpan delay)
    {
        try
        {
            await Task.Delay(delay);
            var environment = await WebViewEnvironment.GetAsync();
            if (_allowExit)
                return;

            _webView = new WebView2();
            _browser = new RingBrowser(_webView) { RetriesFailedPages = true };
            _browser.PageShown += (_, _) => ShowPage();
            _browser.NavigationFailed += (_, failure) => OnNavigationFailed(failure);
            _browser.Stopped += (_, _) => Dispatcher.BeginInvoke(() => RestartBrowser(BrowserRestartDelay));
            Root.Children.Insert(0, _webView);
            await _browser.InitializeAsync(RingNavigation.DashboardUrl, environment);
            StatusLog.Write("browser ready");
        }
        catch (Exception ex)
        {
            StatusLog.Write("webview init failed: " + ex);
            ShowMessage("Doorstep couldn't start the browser view. Use Reload in the tray menu to try again.");
        }
        finally
        {
            _browserStarting = false;
        }
    }

    // The control can't be used again after its browser process ends, so it is replaced.
    private void RestartBrowser(TimeSpan delay)
    {
        if (_allowExit)
            return;

        StatusLog.Write("restarting browser");
        ShowMessage(LoadingMessage);
        if (_webView != null)
            Root.Children.Remove(_webView);
        _browser?.Dispose();
        _browser = null;
        _webView = null;
        WebViewEnvironment.Reset();
        QueueBrowserStart(delay);
    }

    private void ShowPage()
    {
        LoadingText.Visibility = Visibility.Collapsed;
        _webView?.Visibility = Visibility.Visible;
    }

    // The browser view is a native child window that always draws over WPF content,
    // so it has to be hidden for the message to be seen.
    private void ShowMessage(string message)
    {
        LoadingText.Text = message;
        LoadingText.Visibility = Visibility.Visible;
        _webView?.Visibility = Visibility.Hidden;
    }

    private void OnNavigationFailed(NavigationFailure failure)
    {
        // Once a page has been shown, the browser's own error page says what went wrong.
        if (LoadingText.Visibility != Visibility.Visible)
            return;

        ShowMessage(failure.WillRetry
            ? $"Couldn't reach Ring ({failure.Status}). Doorstep will try again shortly."
            : $"Couldn't reach Ring ({failure.Status}). Use Reload in the tray menu.");
    }

    private void Park()
    {
        if (_parked)
            return;

        // Set first, so that the state change below is not taken for the user's own.
        _parked = true;
        _restoreBounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;
        WindowState = WindowState.Normal;

        // Leaving the minimized state can lead back to the maximized one first.
        if (WindowState != WindowState.Normal)
            WindowState = WindowState.Normal;
        SetToolWindow(true);
        Left = ParkedPosition;
        Top = ParkedPosition;
        StatusLog.Write("window parked");
    }

    private void Unpark()
    {
        var bounds = WindowPlacement.Restore(
            _restoreBounds,
            _defaultSize,
            SystemParameters.WorkArea,
            new Rect(
                SystemParameters.VirtualScreenLeft,
                SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth,
                SystemParameters.VirtualScreenHeight));
        SetToolWindow(false);
        Left = bounds.Left;
        Top = bounds.Top;
        Width = bounds.Width;
        Height = bounds.Height;
        if (_maximized)
            WindowState = WindowState.Maximized;
        _parked = false;
        StatusLog.Write("window restored");
    }

    private TaskbarIcon BuildTray()
    {
        var tray = new TaskbarIcon
        {
            ToolTipText = "Doorstep (unofficial)",
            Icon = LoadTrayIcon(),
            MenuActivation = PopupActivationMode.RightClick,
            NoLeftClickDelay = true
        };
        tray.TrayLeftMouseUp += (_, _) => BringToFront();
        tray.TrayRightMouseUp += (_, _) => QueueTrayMenu();
        tray.TrayContextMenuOpen += (_, _) => QueueTrayMenu();
        return tray;
    }

    private void ShowTrayIcon()
    {
        try
        {
            // Efficiency mode would hold the whole process at idle priority for good.
            _tray.ForceCreate(enablesEfficiencyMode: false);
        }
        catch (Exception ex)
        {
            // The icon adds itself later if the taskbar was not ready yet.
            StatusLog.Write("tray icon failed: " + ex.Message);
        }
    }

    private static System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var icon = System.Drawing.Icon.ExtractAssociatedIcon(AppIdentity.ExecutablePath);
            if (icon != null)
                return icon;
        }
        catch (Exception ex)
        {
            StatusLog.Write("tray icon image failed: " + ex.Message);
        }

        return System.Drawing.SystemIcons.Application;
    }

    // One right click raises both tray events, and the menu blocks while it is open.
    private void QueueTrayMenu()
    {
        if (_trayMenuOpen)
            return;

        _trayMenuOpen = true;
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            try
            {
                ShowTrayMenu();
            }
            finally
            {
                _trayMenuOpen = false;
            }
        });
    }

    private void ShowTrayMenu()
    {
        var command = TrayMenu.Show(
            new WindowInteropHelper(this).Handle,
            AppearanceSettings.Mode,
            StartupRegistration.IsEnabled,
            UpdateSettings.CheckAtStartup,
            UpdateChecker.UpdateAvailable);
        switch (command)
        {
            case TrayCommand.Show:
                BringToFront();
                break;
            case TrayCommand.Reload:
                Reload();
                break;
            case TrayCommand.Test:
                ToastService.ShowTest();
                break;
            case TrayCommand.Startup:
                ToggleStartup();
                break;
            case TrayCommand.Check:
                UpdateChecker.Check(announce: true);
                break;
            case TrayCommand.CheckAtStartup:
                UpdateSettings.SetCheckAtStartup(!UpdateSettings.CheckAtStartup);
                break;
            case TrayCommand.Install:
                UpdateChecker.Install();
                break;
            case TrayCommand.AppearanceSystem:
                AppearanceSettings.Set(AppearanceMode.System);
                break;
            case TrayCommand.AppearanceLight:
                AppearanceSettings.Set(AppearanceMode.Light);
                break;
            case TrayCommand.AppearanceDark:
                AppearanceSettings.Set(AppearanceMode.Dark);
                break;
            case TrayCommand.Quit:
                Quit();
                break;
        }
    }

    private void Reload()
    {
        if (_browserStarting)
            return;

        if (_browser?.Core == null)
            RestartBrowser(TimeSpan.Zero);
        else
            _browser.Reload();
    }

    private static void ToggleStartup()
    {
        try
        {
            StartupRegistration.SetEnabled(!StartupRegistration.IsEnabled);
        }
        catch (Exception ex)
        {
            StatusLog.Write("startup registration failed: " + ex.Message);
        }
    }

    private void OnAppearanceChanged()
    {
        WindowTheme.Apply(this);
        _browser?.ApplyAppearance();
        foreach (var popup in OpenPopups())
            popup.ApplyAppearance();
    }

    // A tool window has no taskbar button and is left out of Alt+Tab.
    private void SetToolWindow(bool tool)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
            NativeMethods.SetToolWindow(handle, tool);
    }
}
