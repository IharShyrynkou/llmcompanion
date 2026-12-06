using System.Text.Json;

namespace LLMCompanion.Services;

/// <summary>Snapshot of the QuasarBridge /healthz response.</summary>
public record BridgeStatus(
    string Status,
    string Mode,
    int ClientFrames,
    int ServerFrames,
    bool ConversationLogEnabled,
    int ConversationLogFailures,
    bool DialogueContextEnabled,
    bool HomeAssistantEnabled,
    int McpServersConfigured,
    bool MusicPlaybackEnabled,
    bool AssistantToolsEnabled,
    bool RoutingClassifierEnabled,
    string RoutingDefaultRoute,
    int RoutingRules,
    string AirplayState,
    bool AirplayEnabled,
    string RoutingRevision);

/// <summary>
/// Talks to the QuasarBridge health endpoint. The stand uses a self-signed
/// certificate, so TLS validation is skipped (local homelab).
/// </summary>
public static class BridgeClient
{
    static readonly HttpClient Http = Create();

    static HttpClient Create()
    {
        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true
        };
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(8) };
    }

    public static async Task<BridgeStatus?> FetchAsync(string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl)) return null;
        try
        {
            var url = baseUrl.TrimEnd('/') + "/healthz";
            using var resp = await Http.GetAsync(url);
            if (!resp.IsSuccessStatusCode) return null;
            var json = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            return new BridgeStatus(
                Str(r, "status"), Str(r, "mode"),
                Int(r, "client_frames"), Int(r, "server_frames"),
                Bool(r, "conversation_log_enabled"), Int(r, "conversation_log_failures"),
                Bool(r, "dialogue_context_enabled"), Bool(r, "home_assistant_enabled"),
                Int(r, "mcp_servers_configured"), Bool(r, "music_playback_enabled"),
                Bool(r, "assistant_tools_enabled"), Bool(r, "routing_classifier_enabled"),
                Str(r, "routing_default_route"), Int(r, "routing_rules"),
                NestedStr(r, "airplay", "state"), NestedBool(r, "airplay", "enabled"),
                Str(r, "routing_revision"));
        }
        catch { return null; }
    }

    static bool TryGet(JsonElement e, string p, out JsonElement v) => e.TryGetProperty(p, out v);
    static string Str(JsonElement e, string p) =>
        TryGet(e, p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    static int Int(JsonElement e, string p) =>
        TryGet(e, p, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
    static bool Bool(JsonElement e, string p) =>
        TryGet(e, p, out var v) && v.ValueKind == JsonValueKind.True;
    static string NestedStr(JsonElement e, string obj, string p) =>
        TryGet(e, obj, out var o) && o.ValueKind == JsonValueKind.Object && TryGet(o, p, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? "" : "";
    static bool NestedBool(JsonElement e, string obj, string p) =>
        TryGet(e, obj, out var o) && o.ValueKind == JsonValueKind.Object && TryGet(o, p, out var v) && v.ValueKind == JsonValueKind.True;
}