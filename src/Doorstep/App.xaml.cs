using System.Windows;
using System.Windows.Threading;
using Doorstep.Services;
using Microsoft.Toolkit.Uwp.Notifications;

namespace Doorstep;

public partial class App : Application
{
    private MainWindow? _window;

    public App()
    {
        AppIdentity.SetProcessId();
        InitializeComponent();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
            StatusLog.Write("task error: " + args.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            StatusLog.Write("fatal error: " + args.ExceptionObject);

        var background = HasArg(e.Args, "--background");
        var testToast = HasArg(e.Args, "--test-toast");
        StatusLog.Write(background ? "starting background" : "starting window");

        if (!InstanceManager.TryStart(OnRemoteCommand))
        {
            // Starting with Windows must not raise the window of a copy that is already open.
            if (testToast)
                SignalRunningInstance(InstanceManager.TestToastCommand);
            else if (!background)
                SignalRunningInstance(InstanceManager.ShowCommand);

            Shutdown();
            return;
        }

        AppIdentity.Register();
        AppearanceSettings.Load();
        var toastActivated = ToastNotificationManagerCompat.WasCurrentProcessToastActivated();

        if (!ConfirmDisclaimer())
        {
            Shutdown();
            return;
        }

        try
        {
            _window = new MainWindow();
        }
        catch (Exception ex)
        {
            StatusLog.Write("window failed: " + ex);
            Shutdown();
            return;
        }

        MainWindow = _window;
        if (background && !testToast && !toastActivated)
            _window.StartInTray();

        _window.Show();
        _window.StartShell();
        ActivationRouter.SetHandler(_window.OpenFromToast);

        if (testToast)
            ToastService.ShowTest();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        // Raised for sign-out, for shutdown, and when Setup closes Doorstep to update it.
        StatusLog.Write("session ending");
        _window?.AllowExit();
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        InstanceManager.Release();
        base.OnExit(e);
    }

    private static bool ConfirmDisclaimer()
    {
        if (DisclaimerNotice.IsAcknowledged)
            return true;

        if (new DisclaimerWindow().ShowDialog() != true)
        {
            StatusLog.Write("notice declined");
            return false;
        }

        DisclaimerNotice.Acknowledge();
        StatusLog.Write("notice accepted");
        return true;
    }

    private static void SignalRunningInstance(string command)
    {
        try
        {
            InstanceManager.Signal(command);
            StatusLog.Write("signaled " + command);
        }
        catch (Exception ex)
        {
            StatusLog.Write("signal failed: " + ex.Message);
        }
    }

    private void OnRemoteCommand(string command)
    {
        StatusLog.Write("remote " + command);
        Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
        {
            if (command == InstanceManager.TestToastCommand)
                ToastService.ShowTest();
            else
                _window?.BringToFront();
        });
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Doorstep has to stay up to deliver alerts, so one failed UI action does not end it.
        StatusLog.Write("ui error: " + e.Exception);
        e.Handled = true;
    }

    private static bool HasArg(string[] args, string value) =>
        args.Contains(value, StringComparer.OrdinalIgnoreCase);
}
