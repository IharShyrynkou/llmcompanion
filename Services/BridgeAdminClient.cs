using System.Text.Json;

namespace LLMCompanion.Services;

/// <summary>
/// Talks to the QuasarBridge diagnostics panel (plain HTTP, port 2704) for
/// configuration reads/writes and reload/restart actions. The bridge host is
/// taken from the configured bridge URL; the panel port is the bridge default.
/// </summary>
public static class BridgeAdminClient
{
    public const int PanelPort = 2704;

    static string PanelBase(string bridgeBaseUrl) =>
        $"http://{new Uri(bridgeBaseUrl).Host}:{PanelPort}";

    /// <summary>GET /diagnostics/api/config — current settings with effective values.</summary>
    public static async Task<(JsonDocument? Doc, string? Error)> GetConfigAsync(string bridgeBaseUrl)
    {
        try
        {
            using var http = BridgeClient.FreshClient(10);
            using var resp = await http.GetAsync(PanelBase(bridgeBaseUrl) + "/diagnostics/api/config");
            var json = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode) return (null, ErrorOf(json) ?? $"HTTP {(int)resp.StatusCode}");
            return (JsonDocument.Parse(json), null);
        }
        catch (Exception ex)
        {
            return (null, ex.Message);
        }
    }

    /// <summary>POST /diagnostics/api/config with a {"changes":{...}} body.</summary>
    public static Task<(string Status, string? Error)> PostChangesAsync(string bridgeBaseUrl, string changesJson)
        => PostAsync(bridgeBaseUrl, "/diagnostics/api/config", changesJson);

    /// <summary>POST /diagnostics/api/apply with {"action":"reload"|"restart"}.</summary>
    public static Task<(string Status, string? Error)> ApplyAsync(string bridgeBaseUrl, string action)
        => PostAsync(bridgeBaseUrl, "/diagnostics/api/apply", $"{{\"action\":\"{action}\"}}");

    /// <summary>
    /// POST /diagnostics/api/airplay — receiver on/off plus music remote actions
    /// (pause, resume, stop, next, previous, restart, volume_up, volume_down, volume:N).
    /// </summary>
    public static async Task<(string Message, bool Enabled, bool Playing, string State, string? Error)>
        ControlAirPlayAsync(string bridgeBaseUrl, string action)
    {
        try
        {
            using var http = BridgeClient.FreshClient(20);
            using var resp = await http.PostAsync(PanelBase(bridgeBaseUrl) + "/diagnostics/api/airplay",
                new StringContent($"{{\"action\":\"{action}\"}}", System.Text.Encoding.UTF8, "application/json"));
            var json = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode) return ("", false, false, "", ErrorOf(json) ?? $"HTTP {(int)resp.StatusCode}");
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            var msg = r.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() ?? "" : "";
            var enabled = false; var playing = false; var state = "";
            if (r.TryGetProperty("airplay", out var ap) && ap.ValueKind == JsonValueKind.Object)
            {
                enabled = ap.TryGetProperty("enabled", out var e) && e.ValueKind == JsonValueKind.True;
                playing = ap.TryGetProperty("playing", out var p) && p.ValueKind == JsonValueKind.True;
                state = ap.TryGetProperty("state", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() ?? "" : "";
            }
            return (msg, enabled, playing, state, null);
        }
        catch (Exception ex)
        {
            return ("", false, false, "", ex.Message);
        }
    }

    /// <summary>GET /diagnostics/api/music — what plays now and the queue view.</summary>
    public static async Task<(MusicNow? Now, string? Error)> GetMusicAsync(string bridgeBaseUrl)
    {
        try
        {
            using var http = BridgeClient.FreshClient(10);
            using var resp = await http.GetAsync(PanelBase(bridgeBaseUrl) + "/diagnostics/api/music");
            var json = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode) return (null, ErrorOf(json) ?? $"HTTP {(int)resp.StatusCode}");
            return (ParseMusic(json), null);
        }
        catch (Exception ex)
        {
            return (null, ex.Message);
        }
    }

    /// <summary>POST /diagnostics/api/music with {"action":"next|previous|restart|pause|resume|stop"}.</summary>
    public static async Task<(string Message, MusicNow? Now, string? Error)> PostMusicAsync(string bridgeBaseUrl, string action)
    {
        try
        {
            using var http = BridgeClient.FreshClient(20);
            using var resp = await http.PostAsync(PanelBase(bridgeBaseUrl) + "/diagnostics/api/music",
                new StringContent($"{{\"action\":\"{action}\"}}", System.Text.Encoding.UTF8, "application/json"));
            var json = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode) return ("", null, ErrorOf(json) ?? $"HTTP {(int)resp.StatusCode}");
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            var msg = r.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() ?? "" : "";
            MusicNow? now = r.TryGetProperty("now", out var n) && n.ValueKind == JsonValueKind.Object ? ParseMusicNode(n) : null;
            return (msg, now, null);
        }
        catch (Exception ex)
        {
            return ("", null, ex.Message);
        }
    }

    static MusicNow? ParseMusic(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return ParseMusicNode(doc.RootElement);
        }
        catch { return null; }
    }

    static MusicNow ParseMusicNode(JsonElement r) => new()
    {
        Title = Str(r, "title"),
        Url = Str(r, "url"),
        StreamId = Str(r, "stream_id"),
        Queued = Bool(r, "queued"),
        Paused = Bool(r, "paused"),
        Playing = Bool(r, "playing"),
        OffsetMs = Num(r, "offset_ms"),
        OffsetKnown = Bool(r, "offset_known"),
        PlayerState = Str(r, "player_state"),
        UpdatedAt = Str(r, "updated_at"),
        Queue = r.TryGetProperty("queue", out var q) && q.ValueKind == JsonValueKind.Array
            ? q.EnumerateArray().Select(t => new MusicTrack { Title = Str(t, "title"), Url = Str(t, "url") }).ToList()
            : new List<MusicTrack>(),
    };

    static string Str(JsonElement r, string name) => r.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    static bool Bool(JsonElement r, string name) => r.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
    static long Num(JsonElement r, string name) => r.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0;

    static async Task<(string Status, string? Error)> PostAsync(string bridgeBaseUrl, string path, string body)
    {
        try
        {
            using var http = BridgeClient.FreshClient(15);
            using var resp = await http.PostAsync(PanelBase(bridgeBaseUrl) + path,
                new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
            var json = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode) return ("", ErrorOf(json) ?? $"HTTP {(int)resp.StatusCode}");
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            var status = r.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() ?? "" : "";
            var changed = r.TryGetProperty("changed", out var c) && c.ValueKind == JsonValueKind.Array
                ? string.Join(", ", c.EnumerateArray().Select(v => v.GetString()))
                : "";
            var restart = r.TryGetProperty("restart_required", out var rr) && rr.ValueKind == JsonValueKind.True;
            var scheduled = r.TryGetProperty("restart_scheduled", out var rs) && rs.ValueKind == JsonValueKind.True;
            var parts = new List<string>();
            if (status != "") parts.Add(status);
            if (changed != "") parts.Add($"изменено: {changed}");
            if (restart) parts.Add("⚠️ требуется перезапуск");
            if (scheduled) parts.Add("перезапуск запланирован");
            return (string.Join(" · ", parts), null);
        }
        catch (Exception ex)
        {
            return ("", ex.Message);
        }
    }

    static string? ErrorOf(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String)
                return e.GetString();
        }
        catch { /* not JSON — fall through */ }
        return null;
    }
}

/// <summary>One track of the bridge music queue.</summary>
public sealed class MusicTrack
{
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
}

/// <summary>Snapshot of what the bridge reports as playing now plus its queue.</summary>
public sealed class MusicNow
{
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public string StreamId { get; set; } = "";
    public bool Queued { get; set; }
    public bool Paused { get; set; }
    public bool Playing { get; set; }
    public long OffsetMs { get; set; }
    public bool OffsetKnown { get; set; }
    public string PlayerState { get; set; } = "";
    public string UpdatedAt { get; set; } = "";
    public List<MusicTrack> Queue { get; set; } = new();
}