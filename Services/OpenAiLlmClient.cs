using System.Text;
using System.Text.Json;

namespace LLMCompanion.Services;

/// <summary>
/// OpenAI-compatible chat-completions client (works with llama-server/Bonsai, FreeLLM,
/// Ollama, LM Studio, OpenAI, etc.). Supports SSE streaming and a non-streaming fallback.
/// </summary>
public class OpenAiLlmClient : ILlmClient
{
    // Each call gets a fresh client: a pooled connection can sit on a dead Wi-Fi
    // flow and hang forever, so retries open brand-new sockets.

    static string Endpoint(LlmSettings s)
    {
        var b = (s.BaseUrl ?? "").TrimEnd('/');
        if (b.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) return b;
        if (b.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)) return b + "/chat/completions";
        return b + "/v1/chat/completions";
    }

    static HttpRequestMessage BuildRequest(LlmSettings s, string userMessage, LlmChatOptions opts, bool stream)
    {
        var payload = new
        {
            model = s.Model,
            messages = new object[]
            {
                new { role = "system", content = opts.SystemPrompt },
                new { role = "user", content = userMessage },
            },
            temperature = opts.Temperature,
            max_tokens = opts.MaxTokens,
            stream,
        };

        var req = new HttpRequestMessage(HttpMethod.Post, Endpoint(s));
        req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        if (!string.IsNullOrWhiteSpace(s.ApiKey))
            req.Headers.TryAddWithoutValidation("Authorization", $"Bearer {s.ApiKey}");
        return req;
    }

    public async Task<string> ChatAsync(string userMessage, LlmSettings settings, LlmChatOptions opts, CancellationToken ct = default)
    {
        string? lastError = null;
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                using var req = BuildRequest(settings, userMessage, opts, stream: false);
                using var http = BridgeClient.FreshClient(180);
                using var resp = await http.SendAsync(req, ct);
                var body = await resp.Content.ReadAsStringAsync(ct);
                if (!resp.IsSuccessStatusCode)
                    return $"⚠️ HTTP {(int)resp.StatusCode}: {Truncate(body, 300)}";
                using var doc = JsonDocument.Parse(body);
                var content = doc.RootElement.GetProperty("choices")[0]
                                        .GetProperty("message").GetProperty("content").GetString();
                return string.IsNullOrWhiteSpace(content) ? "(пустой ответ)" : content!;
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                if (attempt < 2) await Task.Delay(400 * attempt, ct);
            }
        }
        return $"⚠️ {lastError}";
    }

    public async Task StreamChatAsync(string userMessage, LlmSettings settings, LlmChatOptions opts, Action<string> onToken, CancellationToken ct = default)
    {
        bool firstToken = false;
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                using var req = BuildRequest(settings, userMessage, opts, stream: true);
                using var http = BridgeClient.FreshClient(180);
                using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    var body = await resp.Content.ReadAsStringAsync(ct);
                    onToken($"⚠️ HTTP {(int)resp.StatusCode}: {Truncate(body, 300)}");
                    return;
                }

                using var reader = new StreamReader(await resp.Content.ReadAsStreamAsync(ct));
                var sb = new StringBuilder();
                string? line;
                while ((line = await reader.ReadLineAsync(ct)) is not null)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                    var data = line.Substring(5).Trim();
                    if (data == "[DONE]") break;
                    try
                    {
                        using var doc = JsonDocument.Parse(data);
                        var delta = doc.RootElement.GetProperty("choices")[0].GetProperty("delta");
                        if (delta.TryGetProperty("content", out var c))
                        {
                            var text = c.GetString();
                            if (!string.IsNullOrEmpty(text))
                            {
                                sb.Append(text);
                                onToken(text);
                                firstToken = true;
                            }
                        }
                    }
                    catch { /* skip keep-alive / partial frames */ }
                }

                if (sb.Length == 0) onToken("(пустой ответ)");
                return;
            }
            catch (Exception ex)
            {
                if (firstToken || attempt == 2) { onToken($"⚠️ {ex.Message}"); return; }
                await Task.Delay(400, ct);
            }
        }
    }

    public async Task<(bool ok, string detail)> TestConnectionAsync(LlmSettings settings, CancellationToken ct = default)
    {
        var url = (settings.BaseUrl ?? "").TrimEnd('/');
        if (!url.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)) url += "/v1";
        string? lastError = null;
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                var req = new HttpRequestMessage(HttpMethod.Get, url + "/models");
                if (!string.IsNullOrWhiteSpace(settings.ApiKey))
                    req.Headers.TryAddWithoutValidation("Authorization", $"Bearer {settings.ApiKey}");
                using var http = BridgeClient.FreshClient(20);
                using var resp = await http.SendAsync(req, ct);
                if (resp.IsSuccessStatusCode)
                    return (true, $"Endpoint доступен: {Endpoint(settings)}");
                return (false, $"HTTP {(int)resp.StatusCode} на {url}/models");
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                if (attempt < 3) await Task.Delay(400 * attempt, ct);
            }
        }
        return (false, lastError ?? "нет ответа");
    }

    static string Truncate(string s, int n) => s.Length <= n ? s : s.Substring(0, n) + "…";
}