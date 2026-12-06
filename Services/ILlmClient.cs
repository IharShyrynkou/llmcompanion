namespace LLMCompanion.Services;

public record LlmChatOptions(string SystemPrompt, double Temperature, int MaxTokens);

public interface ILlmClient
{
    /// <summary>Non-streaming single call. Returns the assistant text (or an error string).</summary>
    Task<string> ChatAsync(string userMessage, LlmSettings settings, LlmChatOptions opts, CancellationToken ct = default);

    /// <summary>Streaming call. Invokes onToken for each content delta as it arrives.</summary>
    Task StreamChatAsync(string userMessage, LlmSettings settings, LlmChatOptions opts, Action<string> onToken, CancellationToken ct = default);

    /// <summary>Quick reachability probe. (ok, human-readable detail).</summary>
    Task<(bool ok, string detail)> TestConnectionAsync(LlmSettings settings, CancellationToken ct = default);
}