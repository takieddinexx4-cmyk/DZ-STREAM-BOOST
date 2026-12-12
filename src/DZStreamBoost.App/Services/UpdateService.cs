using System.Net.Http;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Services;

/// <summary>
/// Update check against GitHub Releases only. No telemetry, no identifiers sent —
/// a plain anonymous GET. Offline/failure is reported honestly.
/// </summary>
public sealed class UpdateService : IUpdateService
{
    public const string CurrentVersion = "1.0.0-beta.2";
    private const string ApiUrl =
        "https://api.github.com/repos/takieddinexx4-cmyk/DZ-STREAM-BOOST/releases/latest";

    public async Task<string> CheckForUpdateAsync(CancellationToken ct = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("DZStreamBoost/" + CurrentVersion);
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using var response = await http.GetAsync(ApiUrl, ct).ConfigureAwait(false);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return $"You are on {CurrentVersion}. No published release was found on GitHub yet.";
            if (!response.IsSuccessStatusCode)
                return $"Update check failed (GitHub returned {(int)response.StatusCode}). You are on {CurrentVersion}.";
            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var tag = doc.RootElement.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
            var url = doc.RootElement.TryGetProperty("html_url", out var u) ? u.GetString() : null;
            if (string.IsNullOrWhiteSpace(tag))
                return $"Update check returned no version. You are on {CurrentVersion}.";
            var latest = tag.TrimStart('v', 'V');
            return string.Equals(latest, CurrentVersion, StringComparison.OrdinalIgnoreCase)
                ? $"You are on the latest version ({CurrentVersion})."
                : $"A newer version is available: {latest} (you have {CurrentVersion}). Download: {url}";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return $"Update check failed (offline or GitHub unreachable). You are on {CurrentVersion}. " +
                   "No data was sent.";
        }
    }
}
