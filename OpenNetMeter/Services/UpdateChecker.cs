using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using OpenNetMeter.Utilities;

namespace OpenNetMeter.Services;

public static class UpdateChecker
{
    private const string PortableAssetName = "OpenNetMeter-Chinese-win-x64.exe";

    public static async Task<(Version? latestVersion, string? downloadUrl)> CheckForUpdatesAsync()
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.Add("User-Agent", "OpenNetMeter-Chinese");

        using var response = await client.GetAsync($"https://api.github.com/repos/{ExternalLinks.ForkRepository}/releases/latest");
        if (!response.IsSuccessStatusCode)
        {
            return (null, null);
        }

        await using var stream = await response.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        JsonElement root = document.RootElement;

        if (!root.TryGetProperty("tag_name", out JsonElement tagElement))
        {
            return (null, null);
        }

        string? latestTag = tagElement.GetString();
        if (string.IsNullOrWhiteSpace(latestTag))
        {
            return (null, null);
        }

        string normalizedVersion = latestTag.Trim();
        if (normalizedVersion.StartsWith('v') || normalizedVersion.StartsWith('V'))
        {
            normalizedVersion = normalizedVersion[1..];
        }

        if (!Version.TryParse(normalizedVersion, out Version? latestVersion))
        {
            return (null, null);
        }

        if (root.TryGetProperty("assets", out JsonElement assetsElement) &&
            assetsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetsElement.EnumerateArray())
            {
                if (asset.TryGetProperty("name", out var name) && name.ValueEquals(PortableAssetName) &&
                    asset.TryGetProperty("browser_download_url", out var downloadUrl))
                    return (latestVersion, downloadUrl.GetString());
            }
        }

        return (latestVersion, null);
    }
}

