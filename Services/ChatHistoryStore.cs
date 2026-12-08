using System.Text.Json;
using LLMCompanion.Models;

namespace LLMCompanion.Services;

/// <summary>Persists the chat transcript to app-private storage so it survives restarts.</summary>
public static class ChatHistoryStore
{
    static string FilePath => System.IO.Path.Combine(FileSystem.AppDataDirectory, "chat-history.json");
    static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

    public static List<ChatMessage> Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new List<ChatMessage>();
            return JsonSerializer.Deserialize<List<ChatMessage>>(File.ReadAllText(FilePath), Opts) ?? new List<ChatMessage>();
        }
        catch { return new List<ChatMessage>(); }
    }

    public static void Save(IEnumerable<ChatMessage> messages)
    {
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(messages, Opts)); }
        catch { /* best effort: chat keeps working without persistence */ }
    }
}