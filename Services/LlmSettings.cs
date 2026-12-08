namespace LLMCompanion.Services;

/// <summary>Everything the app needs to talk to an OpenAI-compatible LLM.</summary>
public class LlmSettings
{
    public string BaseUrl { get; set; } = "http://192.168.0.176:8080/v1";
    public string Model { get; set; } = "Qwen4-35B-A3B-Heretic-t78";
    public string ApiKey { get; set; } = "ollama";
    public string SystemPrompt { get; set; } = "Ты полезный ассистент. Отвечай кратко и по делу на русском языке.";
    public double Temperature { get; set; } = 0.7;
    public int MaxTokens { get; set; } = 1024;
    public string ActivePreset { get; set; } = "Qwen4-35B (локально)";

    /// <summary>QuasarBridge base URL (healthz at /healthz). Self-signed TLS is tolerated.</summary>
    public string BridgeUrl { get; set; } = "https://192.168.0.122:8443";

    /// <summary>GitHub "owner/repo" whose releases the app checks for updates. Empty = skip.</summary>
    public string GitHubRepo { get; set; } = "IharShyrynkou/llmcompanion";

    /// <summary>Telegram chat ID where support feedback is sent (from the «Поддержка» tab). Empty = not set yet.</summary>
    public string TelegramChatId { get; set; } = "";
}

/// <summary>Built-in LLM backends for the home lab. All editable in Settings.</summary>
public static class LlmPresets
{
    public static readonly (string Name, LlmSettings S)[] All =
    {
        ("Qwen4-35B (локально)", new LlmSettings
        {
            BaseUrl = "http://192.168.0.176:8080/v1",
            Model = "Qwen4-35B-A3B-Heretic-t78",
            ApiKey = "ollama",
            SystemPrompt = "Ты полезный ассистент. Отвечай кратко и по делу на русском языке.",
            Temperature = 0.7,
            MaxTokens = 1024,
        }),
        ("FreeLLM (gemini-3.5-flash-lite)", new LlmSettings
        {
            BaseUrl = "http://192.168.0.176:3001/v1",
            Model = "gemini-3.5-flash-lite",
            ApiKey = "",
            SystemPrompt = "Ты полезный ассистент. Отвечай кратко на русском языке.",
            Temperature = 0.7,
            MaxTokens = 1024,
        }),
        ("Свой endpoint", new LlmSettings
        {
            BaseUrl = "http://",
            Model = "",
            ApiKey = "",
            SystemPrompt = "Ты полезный ассистент.",
            Temperature = 0.7,
            MaxTokens = 1024,
        }),
    };
}