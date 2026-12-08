using System.Text.Json;
using Microsoft.Maui.Storage;

namespace LLMCompanion.Services;

/// <summary>Loads/saves LlmSettings as JSON in the app data directory.</summary>
public class LlmSettingsStore
{
    const string FileName = "llm-settings.json";

    string FilePath => Path.Combine(FileSystem.AppDataDirectory, FileName);

    public LlmSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var s = JsonSerializer.Deserialize<LlmSettings>(json);
                if (s is not null) return Migrate(s);
            }
        }
        catch { /* fall through to defaults */ }
        return new LlmSettings();
    }

    /// <summary>Upgrades stale saved settings (old localhost defaults) to the current home-lab defaults.</summary>
    static LlmSettings Migrate(LlmSettings s)
    {
        bool IsLocal(string u) =>
            u.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
            u.Contains("localhost", StringComparison.OrdinalIgnoreCase) ||
            u.Contains("0.0.0.0", StringComparison.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(s.BaseUrl) || IsLocal(s.BaseUrl))
            s.BaseUrl = "http://192.168.0.176:8080/v1";
        if (string.IsNullOrWhiteSpace(s.ApiKey))
            s.ApiKey = "ollama";
        if (string.IsNullOrWhiteSpace(s.BridgeUrl) || IsLocal(s.BridgeUrl))
            s.BridgeUrl = "https://192.168.0.122:8443";
        return s;
    }

    public void Save(LlmSettings s)
    {
        try
        {
            var json = JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(FilePath, json);
        }
        catch { /* non-fatal */ }
    }
}