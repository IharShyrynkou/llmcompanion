using System.Text.Json;
using Microsoft.Maui.Storage;

namespace LLMCompanion.Services;

/// <summary>Лайки треков пульта музыки: хранятся локально в AppData приложения.</summary>
public static class LikeStore
{
    static string StorePath => Path.Combine(FileSystem.AppDataDirectory, "likes.json");

    static List<string> Load()
    {
        try
        {
            if (File.Exists(StorePath))
                return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(StorePath)) ?? new List<string>();
        }
        catch { /* повреждённый файл — начинаем с чистого списка */ }
        return new List<string>();
    }

    static void Save(List<string> liked)
    {
        try { File.WriteAllText(StorePath, JsonSerializer.Serialize(liked)); } catch { /* не критично */ }
    }

    public static bool Contains(string title) =>
        Load().Exists(t => string.Equals(t, title, StringComparison.OrdinalIgnoreCase));

    /// <summary>Переключает лайк трека; возвращает true, если трек теперь лайкнут.</summary>
    public static bool Toggle(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return false;
        var liked = Load();
        var existing = liked.FindIndex(t => string.Equals(t, title, StringComparison.OrdinalIgnoreCase));
        var nowLiked = existing < 0;
        if (existing >= 0) liked.RemoveAt(existing);
        else liked.Add(title);
        Save(liked);
        return nowLiked;
    }
}