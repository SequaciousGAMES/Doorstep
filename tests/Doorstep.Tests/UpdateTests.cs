using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Doorstep.Services;

namespace Doorstep.Tests;

public class UpdateTests
{
    private const string SetupUrl =
        "https://github.com/SequaciousGAMES/Doorstep/releases/download/v1.2.0/DoorstepSetup.exe";

    [Fact]
    public void A_release_is_read_from_the_github_answer()
    {
        var release = GitHubRelease.Parse($$"""
            {
              "tag_name": "v1.2.0",
              "html_url": "https://github.com/SequaciousGAMES/Doorstep/releases/tag/v1.2.0",
              "assets": [
                { "name": "Doorstep-win-x64.zip", "browser_download_url": "https://github.com/x.zip", "size": 9 },
                { "name": "DoorstepSetup.exe", "browser_download_url": "{{SetupUrl}}", "size": 42, "digest": "sha256:ABCD" }
              ]
            }
            """);

        Assert.Equal(new Version(1, 2, 0, 0), release.Version);
        Assert.Equal("https://github.com/SequaciousGAMES/Doorstep/releases/tag/v1.2.0", release.Page);
        Assert.Equal(new SetupDownload(SetupUrl, 42, "ABCD"), release.Setup);
    }

    [Fact]
    public void A_setup_program_from_another_place_is_not_offered()
    {
        var release = GitHubRelease.Parse("""
            {
              "tag_name": "v2.0",
              "html_url": "https://evil.example/",
              "assets": [
                { "name": "DoorstepSetup.exe", "browser_download_url": "https://evil.example/DoorstepSetup.exe", "digest": null }
              ]
            }
            """);

        Assert.Null(release.Setup);
        Assert.Equal("https://github.com/SequaciousGAMES/Doorstep/releases/latest", release.Page);
    }

    [Theory]
    [InlineData(SetupUrl, true)]
    [InlineData("http://github.com/SequaciousGAMES/Doorstep/releases/download/v1/DoorstepSetup.exe", false)]
    [InlineData("https://github.com/evil/SequaciousGAMES/Doorstep/releases/download/v1/DoorstepSetup.exe", false)]
    [InlineData("https://github.com/SequaciousGAMES/Doorstep/releases/download/v1/other.exe", false)]
    public void Only_the_projects_own_setup_program_is_run(string uri, bool accepted) =>
        Assert.Equal(accepted, GitHubRelease.IsSetupDownload(uri));

    [Theory]
    [InlineData("v1.2.3", "1.2.3.0")]
    [InlineData("1.2", "1.2.0.0")]
    [InlineData("V2.0.0-beta.1", "2.0.0.0")]
    [InlineData("latest", null)]
    [InlineData(null, null)]
    public void Release_tags_are_read_as_versions(string? tag, string? expected)
    {
        Assert.Equal(expected != null, GitHubRelease.TryParseVersion(tag, out var version));
        if (expected != null)
            Assert.Equal(Version.Parse(expected), version);
    }

    [Fact]
    public void The_result_of_a_check_is_described()
    {
        var release = new GitHubRelease(new Version(1, 1, 0, 0), "", null);

        Assert.Equal("Version 1.1.0 is up to date.", UpdateChecker.DescribeLatest(release, release.Version));
        Assert.Equal(
            "Version 1.2.0 is newer than the latest release, 1.1.0.",
            UpdateChecker.DescribeLatest(release, new Version(1, 2, 0, 0)));
        Assert.Equal("No Doorstep release was found.", UpdateChecker.DescribeLatest(null, release.Version));
        Assert.Equal("1.1.0.4", UpdateChecker.Format(new Version(1, 1, 0, 4)));
    }

    [Fact]
    public async Task A_download_has_to_match_the_release()
    {
        var file = Path.GetTempFileName();
        try
        {
            var content = Encoding.UTF8.GetBytes("setup");
            await File.WriteAllBytesAsync(file, content);
            var hash = Convert.ToHexString(SHA256.HashData(content));

            await UpdateInstaller.VerifyAsync(file, new SetupDownload(SetupUrl, 5, hash));
            await UpdateInstaller.VerifyAsync(file, new SetupDownload(SetupUrl, null, null));
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                UpdateInstaller.VerifyAsync(file, new SetupDownload(SetupUrl, 6, hash)));
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                UpdateInstaller.VerifyAsync(file, new SetupDownload(SetupUrl, 5, new string('0', 64))));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void An_update_goes_over_the_copy_that_is_running()
    {
        var machine = new InstalledCopy(Path.GetFullPath("machine"), AllUsers: true);
        var user = new InstalledCopy(Path.GetFullPath("user"), AllUsers: false);

        Assert.Same(user, InstalledCopy.Choose(machine, user, user.Folder + Path.DirectorySeparatorChar));
        Assert.Same(machine, InstalledCopy.Choose(machine, null, "elsewhere"));
        Assert.Null(InstalledCopy.Choose(machine, user, "elsewhere"));
        Assert.Contains($"/ALLUSERS /DIR=\"{machine.Folder}\"", UpdateInstaller.BuildArguments(machine));
        Assert.Contains("/CURRENTUSER", UpdateInstaller.BuildArguments(user));
        Assert.Equal("", UpdateInstaller.BuildArguments(null));
    }

    // Version 1.0.0 looked under a key that Setup never wrote, so it never found itself.
    [Fact]
    public void The_uninstall_key_is_the_one_that_setup_writes()
    {
        var script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Doorstep.iss"));
        var id = Regex.Match(script, "#define MyAppId \"(.+)\"").Groups[1].Value;
        var appId = Regex.Match(script, "(?m)^AppId=(.+?)\\r?$").Groups[1].Value.Replace("{#MyAppId}", id);

        // Setup reads {{ as one literal brace and leaves closing braces alone.
        var written = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + appId.Replace("{{", "{") + "_is1";
        Assert.Equal(InstalledCopy.UninstallKey, written);
    }
}
