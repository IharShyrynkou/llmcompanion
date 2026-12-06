using LLMCompanion.Services;

namespace LLMCompanion;

/// <summary>Tiny service locator so pages can reach the LLM client + settings without DI plumbing.</summary>
public static class AppServices
{
    public static LlmSettingsStore Store = null!;
    public static LlmSettings Current = null!;
    public static ILlmClient Llm = null!;
}