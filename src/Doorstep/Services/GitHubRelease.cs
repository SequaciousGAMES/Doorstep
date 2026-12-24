using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace Doorstep.Services;

/// <summary>The setup program attached to a release.</summary>
internal sealed record SetupDownload(string Url, long? Size, string? Sha256);

/// <summary>A published Doorstep release.</summary>
internal sealed record GitHubRelease(Version Version, string Page, SetupDownload? Setup)
{
    private const string SetupName = "DoorstepSetup.exe";
    private const string ReleasesPath = "/SequaciousGAMES/Doorstep/releases";
    private const string LatestPage = "https://github.com" + ReleasesPath + "/latest";
    private const string LatestApi = "https://api.github.com/repos" + ReleasesPath + "/latest";

    /// <summary>Asks GitHub for the latest release. Returns null when there is none.</summary>
    public static async Task<GitHubRelease?> FetchLatestAsync(HttpClient http)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestApi);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        using var response = await http.SendAsync(request, timeout.Token);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return Parse(await response.Content.ReadAsStringAsync(timeout.Token));
    }

    /// <summary>Whether an address is one of Doorstep's own release pages.</summary>
    public static bool IsReleasePage(string? uri)
    {
        if (!TryGetGitHubPath(uri, out var path))
            return false;

        return path.TrimEnd('/').Equals(ReleasesPath, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(ReleasesPath + "/", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether an address is the setup program of one of Doorstep's own releases.</summary>
    internal static bool IsSetupDownload(string? uri) =>
        TryGetGitHubPath(uri, out var path)
        && path.StartsWith(ReleasesPath + "/download/", StringComparison.OrdinalIgnoreCase)
        && path.EndsWith("/" + SetupName, StringComparison.OrdinalIgnoreCase);

    internal static GitHubRelease Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var tag = GetString(root, "tag_name");
        if (!TryParseVersion(tag, out var version))
            throw new FormatException($"The release tag \"{tag}\" is not a version.");

        var page = GetString(root, "html_url");
        return new GitHubRelease(version, IsReleasePage(page) ? page! : LatestPage, FindSetup(root));
    }

    /// <summary>Reads a tag such as v1.2.3. A missing part counts as zero, so that 1.2 equals 1.2.0.</summary>
    internal static bool TryParseVersion(string? tag, out Version version)
    {
        var text = (tag ?? "").Trim().TrimStart('v', 'V').Split('-')[0];
        if (!Version.TryParse(text, out var parsed))
        {
            version = new Version(0, 0, 0, 0);
            return false;
        }

        version = Normalize(parsed);
        return true;
    }

    internal static Version Normalize(Version version) => new(
        version.Major,
        version.Minor,
        Math.Max(version.Build, 0),
        Math.Max(version.Revision, 0));

    private static SetupDownload? FindSetup(JsonElement release)
    {
        if (!release.TryGetProperty("assets", out var assets))
            return null;

        foreach (var asset in assets.EnumerateArray())
        {
            if (!SetupName.Equals(GetString(asset, "name"), StringComparison.OrdinalIgnoreCase))
                continue;

            var url = GetString(asset, "browser_download_url");
            if (!IsSetupDownload(url))
                return null;

            long? size = asset.TryGetProperty("size", out var value) && value.TryGetInt64(out var bytes)
                ? bytes
                : null;
            return new SetupDownload(url!, size, ReadSha256(GetString(asset, "digest")));
        }

        return null;
    }

    private static string? ReadSha256(string? digest)
    {
        const string prefix = "sha256:";
        return digest != null && digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? digest[prefix.Length..]
            : null;
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool TryGetGitHubPath(string? uri, out string path)
    {
        path = "";
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed)
            || parsed.Scheme != Uri.UriSchemeHttps
            || !parsed.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
            return false;

        path = parsed.AbsolutePath;
        return true;
    }
}
