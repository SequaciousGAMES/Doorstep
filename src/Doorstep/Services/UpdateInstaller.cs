using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;

namespace Doorstep.Services;

/// <summary>Downloads the setup program, checks it, and runs it.</summary>
internal static class UpdateInstaller
{
    private static readonly string DownloadFolder = Path.Combine(Path.GetTempPath(), "DoorstepUpdate");

    /// <summary>Downloads the setup program and returns its path. Throws when it does not match the release.</summary>
    public static async Task<string> DownloadAsync(HttpClient http, SetupDownload setup)
    {
        // Setup programs from earlier updates are of no further use.
        if (Directory.Exists(DownloadFolder))
            Directory.Delete(DownloadFolder, recursive: true);
        Directory.CreateDirectory(DownloadFolder);

        var file = Path.Combine(DownloadFolder, "DoorstepSetup.exe");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        using var response = await http.GetAsync(
            setup.Url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();
        await using (var input = await response.Content.ReadAsStreamAsync(timeout.Token))
        await using (var output = File.Create(file))
            await input.CopyToAsync(output, timeout.Token);

        await VerifyAsync(file, setup);
        MarkFromInternet(file);
        StatusLog.Write("update downloaded " + file);
        return file;
    }

    /// <summary>
    /// Starts the setup program. It closes Doorstep when it is ready to replace the files,
    /// and opens the new version afterward.
    /// </summary>
    public static Process? Start(string setup, InstalledCopy? copy)
    {
        StatusLog.Write(copy == null ? "update opening setup wizard" : "update installing over " + copy.Folder);
        return Process.Start(new ProcessStartInfo(setup)
        {
            UseShellExecute = true,
            Arguments = BuildArguments(copy)
        });
    }

    internal static async Task VerifyAsync(string file, SetupDownload setup)
    {
        await using var stream = File.OpenRead(file);
        if (setup.Size is { } size && stream.Length != size)
            throw new InvalidDataException($"The download has {stream.Length} bytes instead of {size}.");

        if (setup.Sha256 == null)
            return;

        var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream));
        if (!hash.Equals(setup.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The download does not match the checksum of the release.");
    }

    /// <summary>With no installed copy to replace, the wizard opens and asks where to install.</summary>
    internal static string BuildArguments(InstalledCopy? copy)
    {
        if (copy == null)
            return "";

        var scope = copy.AllUsers ? "/ALLUSERS" : "/CURRENTUSER";
        return "/SILENT /NORESTART /NORESTARTAPPLICATIONS /CLOSEAPPLICATIONS /FORCECLOSEAPPLICATIONS "
            + $"/launch=1 {scope} /DIR=\"{copy.Folder}\"";
    }

    // Windows then checks the file as it would one from a browser.
    private static void MarkFromInternet(string path)
    {
        try
        {
            File.WriteAllText(
                path + ":Zone.Identifier",
                "[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=https://github.com/SequaciousGAMES/Doorstep/releases\r\n");
        }
        catch (Exception ex)
        {
            StatusLog.Write("update mark failed: " + ex.Message);
        }
    }
}
