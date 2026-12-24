using System.Net;
using System.Net.Http;
using System.Reflection;

namespace Doorstep.Services;

/// <summary>Checks for a newer release and installs it, with a notification for each result. Use this from the UI thread.</summary>
internal static class UpdateChecker
{
    private const string AppName = "Doorstep";
    private const string NotificationId = "update";

    private static readonly Version CurrentVersion = GitHubRelease.Normalize(
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0));

    private static readonly HttpClient Http = CreateClient();
    private static GitHubRelease? _available;
    private static bool _checking;
    private static bool _announce;
    private static bool _installing;

    public static bool UpdateAvailable => _available?.Setup != null;

    /// <summary>Checks for a newer release. Without announce, only an available update is reported.</summary>
    public static async void Check(bool announce)
    {
        // Asking again while a check is running makes that check report its result.
        _announce |= announce;
        if (_checking)
            return;

        _checking = true;
        try
        {
            var latest = await FetchAsync();
            if (_available != null)
                AnnounceAvailable(_available);
            else if (_announce)
                Notify(DescribeLatest(latest, CurrentVersion));
        }
        catch (Exception ex)
        {
            StatusLog.Write("update check failed: " + ex.Message);
            if (_announce)
                Notify("Couldn't check for updates.");
        }
        finally
        {
            _announce = false;
            _checking = false;
        }
    }

    /// <summary>Downloads the newer release and runs its setup program.</summary>
    public static async void Install()
    {
        if (_installing)
            return;

        _installing = true;
        try
        {
            // Checked again, because the update may have been found days ago.
            var latest = await FetchAsync();
            if (_available == null)
                Notify(DescribeLatest(latest, CurrentVersion));
            else if (_available.Setup == null)
                AnnounceAvailable(_available);
            else
                await InstallAsync(_available.Version, _available.Setup);
        }
        catch (Exception ex)
        {
            StatusLog.Write("update install failed: " + ex.Message);
            Notify("Couldn't install the update.");
        }
        finally
        {
            _installing = false;
        }
    }

    internal static string DescribeLatest(GitHubRelease? latest, Version current)
    {
        if (latest == null)
            return "No Doorstep release was found.";

        return current > latest.Version
            ? $"Version {Format(current)} is newer than the latest release, {Format(latest.Version)}."
            : $"Version {Format(current)} is up to date.";
    }

    /// <summary>Shows the fourth part of a version only when it is used.</summary>
    internal static string Format(Version version) => version.ToString(version.Revision > 0 ? 4 : 3);

    private static async Task<GitHubRelease?> FetchAsync()
    {
        var latest = await GitHubRelease.FetchLatestAsync(Http);
        _available = latest != null && latest.Version > CurrentVersion ? latest : null;
        StatusLog.Write(latest == null
            ? "update check found no release"
            : $"update check {Format(CurrentVersion)} latest {Format(latest.Version)}");
        return latest;
    }

    private static async Task InstallAsync(Version version, SetupDownload download)
    {
        Notify($"Downloading version {Format(version)}.");
        var file = await UpdateInstaller.DownloadAsync(Http, download);
        using var setup = UpdateInstaller.Start(file, InstalledCopy.Find());
        if (setup == null)
        {
            Notify("Couldn't start the update.");
            return;
        }

        // A successful update closes Doorstep before Setup ends. Still running after that
        // means Setup was canceled or failed, or that it installed a copy somewhere else.
        await setup.WaitForExitAsync();
        StatusLog.Write($"update setup ended with {setup.ExitCode}");
        if (setup.ExitCode != 0)
            Notify($"Version {Format(version)} was not installed.");
    }

    private static void AnnounceAvailable(GitHubRelease release)
    {
        var body = $"Version {Format(release.Version)} is available";
        body += release.Setup == null ? ", but the setup program was not published." : ".";
        ToastService.Show(AppName, body, NotificationId, release.Page, offerInstall: release.Setup != null);
    }

    private static void Notify(string message) => ToastService.Show(AppName, message, NotificationId);

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
        {
            // Each request sets its own limit.
            Timeout = Timeout.InfiniteTimeSpan
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"Doorstep/{Format(CurrentVersion)}");
        return client;
    }
}
