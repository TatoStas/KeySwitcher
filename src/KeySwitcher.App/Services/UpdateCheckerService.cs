using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace KeySwitcher.App.Services;

public sealed record UpdateCheckResult(bool Success, bool IsUpdateAvailable, string CurrentVersion, string LatestVersion, string ReleaseUrl);

public static class UpdateCheckerService
{
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/TatoStas/KeySwitcher/releases/latest";
    public const string ReleasesPageUrl = "https://github.com/TatoStas/KeySwitcher/releases/latest";

    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromSeconds(8)
    };

    static UpdateCheckerService()
    {
        Client.DefaultRequestHeaders.UserAgent.ParseAdd("KeySwitcher-UpdateChecker/1.0");
        Client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    public static string GetCurrentVersionString()
    {
        var ver = Assembly.GetExecutingAssembly().GetName().Version;
        if (ver is null) return "1.0.2";
        return ver.Build >= 0 ? $"{ver.Major}.{ver.Minor}.{ver.Build}" : $"{ver.Major}.{ver.Minor}.0";
    }

    public static async Task<UpdateCheckResult> CheckForUpdatesAsync()
    {
        string currentStr = GetCurrentVersionString();
        try
        {
            using var resp = await Client.GetAsync(LatestReleaseApiUrl);
            if (!resp.IsSuccessStatusCode)
                return new UpdateCheckResult(false, false, currentStr, currentStr, ReleasesPageUrl);

            using var stream = await resp.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);
            string tag = doc.RootElement.TryGetProperty("tag_name", out var tagEl)
                ? tagEl.GetString() ?? currentStr
                : currentStr;
            string htmlUrl = doc.RootElement.TryGetProperty("html_url", out var urlEl)
                ? urlEl.GetString() ?? ReleasesPageUrl
                : ReleasesPageUrl;

            string normalizedLatest = tag.Trim().TrimStart('v', 'V');
            bool newer = Version.TryParse(normalizedLatest, out var latestVer)
                && Version.TryParse(currentStr, out var currVer)
                && latestVer > currVer;

            return new UpdateCheckResult(true, newer, currentStr, normalizedLatest, htmlUrl);
        }
        catch
        {
            return new UpdateCheckResult(false, false, currentStr, currentStr, ReleasesPageUrl);
        }
    }
}
