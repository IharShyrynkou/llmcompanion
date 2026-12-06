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
                if (s is not null) return s;
            }
        }
        catch { /* fall through to defaults */ }
        return new LlmSettings();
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