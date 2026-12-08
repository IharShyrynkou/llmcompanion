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
    /// <summary>
    /// Fresh client per attempt: some Android Wi-Fi stacks steer individual sockets
    /// onto a dead MLO link, so a pooled connection can hang forever. A brand-new
    /// handler per retry gives the connect a fresh socket (and fresh flow steering).
    /// </summary>
    public static HttpClient FreshClient(double timeoutSeconds)
    {
        var handler = new SocketsHttpHandler
        {
            SslOptions = new System.Net.Security.SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, _, _, _) => true
            },
            ConnectCallback = ConnectV4Async,
        };
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
    }

    /// <summary>
    /// Forces a plain IPv4 TCP connect. Some Android devices (ColorOS/OPO) hang the
    /// default IPv6-first socket towards private LAN addresses while internet targets
    /// connect fine, so both homelab clients use this callback.
    /// </summary>
    public static async ValueTask<Stream> ConnectV4Async(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var ep = context.DnsEndPoint;
        var tcp = new System.Net.Sockets.TcpClient(System.Net.Sockets.AddressFamily.InterNetwork);
        await tcp.ConnectAsync(ep.Host, ep.Port, ct).ConfigureAwait(false);
        return tcp.GetStream();
    }

    public static async Task<(BridgeStatus? Status, string? Error)> FetchAsync(string baseUrl, int attempts = 3)
    {
        if (string.IsNullOrWhiteSpace(baseUrl)) return (null, "адрес моста пустой");
        string? lastError = null;
        var swTotal = System.Diagnostics.Stopwatch.StartNew();
        for (int attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                var url = baseUrl.TrimEnd('/') + "/healthz";
                using var http = FreshClient(12);
                using var resp = await http.GetAsync(url);
                if (!resp.IsSuccessStatusCode) return (null, $"HTTP {(int)resp.StatusCode} на {url}");
                var json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var r = doc.RootElement;
                var st = new BridgeStatus(
                Str(r, "status"), Str(r, "mode"),
                Int(r, "client_frames"), Int(r, "server_frames"),
                Bool(r, "conversation_log_enabled"), Int(r, "conversation_log_failures"),
                Bool(r, "dialogue_context_enabled"), Bool(r, "home_assistant_enabled"),
                Int(r, "mcp_servers_configured"), Bool(r, "music_playback_enabled"),
                Bool(r, "assistant_tools_enabled"), Bool(r, "routing_classifier_enabled"),
                Str(r, "routing_default_route"), Int(r, "routing_rules"),
                NestedStr(r, "airplay", "state"), NestedBool(r, "airplay", "enabled"),
                Str(r, "routing_revision"));
                BridgeLogStore.Add("bridge", $"healthz OK {swTotal.ElapsedMilliseconds} ms · mode {st.Mode} · кадры {st.ClientFrames}→{st.ServerFrames} · правил {st.RoutingRules}");
                return (st, null);
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                if (attempt < attempts) await Task.Delay(400 * attempt);
            }
        }
        BridgeLogStore.Add("bridge", $"healthz FAIL после {attempts} попыток ({swTotal.ElapsedMilliseconds} ms): {lastError ?? "мост недоступен"}");
        return (null, lastError ?? "мост недоступен");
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