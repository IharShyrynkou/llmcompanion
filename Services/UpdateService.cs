using System.Text.Json;

namespace LLMCompanion.Services;

/// <summary>Result of a GitHub "latest release" check.</summary>
public record UpdateInfo(bool HasUpdate, string Version, string DownloadUrl, string Notes);

/// <summary>
/// Checks a GitHub repository's latest release for a newer APK.
/// Uses the public GitHub API (no auth needed for public repos).
/// </summary>
public static class UpdateService
{
    static readonly HttpClient Http = Create();

    static HttpClient Create()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("LLMCompanion/1.0");
        return c;
    }

    /// <summary>ownerRepo is "owner/repo", e.g. "ihar/llmcompanion". Returns null on failure.</summary>
    public static async Task<UpdateInfo?> CheckLatestAsync(string ownerRepo)
    {
        if (string.IsNullOrWhiteSpace(ownerRepo) || !ownerRepo.Contains('/')) return null;
        try
        {
            var url = $"https://api.github.com/repos/{ownerRepo.Trim()}/releases/latest";
            using var resp = await Http.GetAsync(url);
            if (!resp.IsSuccessStatusCode) return null;
            var json = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;

            var tag = Str(r, "tag_name");
            var notes = Str(r, "body");

            string apkUrl = "";
            if (r.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in assets.EnumerateArray())
                {
                    var name = Str(a, "name");
                    if (name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                    {
                        apkUrl = Str(a, "browser_download_url");
                        break;
                    }
                }
            }

            return new UpdateInfo(!string.IsNullOrEmpty(tag), tag, apkUrl, notes);
        }
        catch { return null; }
    }

    static string Str(JsonElement e, string p) =>
        e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}