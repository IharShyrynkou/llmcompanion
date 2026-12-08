namespace LLMCompanion.Services;

/// <summary>One line of the persisted bridge / network / Alice-activity journal.</summary>
public class BridgeLogEntry
{
    public DateTime Time { get; set; }
    public string Category { get; set; } = "bridge"; // bridge | net | alice
    public string Text { get; set; } = "";
}

/// <summary>
/// Small rolling journal persisted to AppData (bridge-log.json). The bridge only
/// exposes /healthz over HTTP, so the app records its own observations: every
/// healthz poll with latency and counters, network probes, and Alice activity
/// deltas between polls. Newest entries are kept last; capped at <see cref="Cap"/>.
/// </summary>
public static class BridgeLogStore
{
    const int Cap = 400;
    static List<BridgeLogEntry>? _entries;
    static readonly object Lock = new();

    static string FilePath => Path.Combine(Microsoft.Maui.Storage.FileSystem.AppDataDirectory, "bridge-log.json");

    public static List<BridgeLogEntry> Entries
    {
        get { lock (Lock) { _entries ??= Load(); return _entries; } }
    }

    public static void Add(string category, string text)
    {
        lock (Lock)
        {
            var list = _entries ??= Load();
            list.Add(new BridgeLogEntry { Time = DateTime.Now, Category = category, Text = text });
            if (list.Count > Cap) list.RemoveRange(0, list.Count - Cap);
            Save(list);
        }
    }

    public static void Clear()
    {
        lock (Lock) { _entries = new List<BridgeLogEntry>(); Save(_entries); }
    }

    static List<BridgeLogEntry> Load()
    {
        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<List<BridgeLogEntry>>(File.ReadAllText(FilePath)) ?? new List<BridgeLogEntry>();
        }
        catch { return new List<BridgeLogEntry>(); }
    }

    static void Save(List<BridgeLogEntry> list)
    {
        try
        {
            File.WriteAllText(FilePath, System.Text.Json.JsonSerializer.Serialize(list,
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* journal is best-effort */ }
    }
}