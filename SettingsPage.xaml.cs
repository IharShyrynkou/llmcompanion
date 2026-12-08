using LLMCompanion.Services;

namespace LLMCompanion;

public partial class SettingsPage : ContentPage
{
    public SettingsPage()
    {
        InitializeComponent();
        PresetPicker.ItemsSource = LlmPresets.All.Select(p => p.Name).ToList();
        PresetPicker.SelectedIndexChanged += OnPresetSelected;
        Load(AppServices.Current);
    }

    void Load(LlmSettings s)
    {
        BaseUrlEntry.Text = s.BaseUrl;
        ModelEntry.Text = s.Model;
        ApiKeyEntry.Text = s.ApiKey;
        SystemPromptEditor.Text = s.SystemPrompt;
        TempSlider.Value = (float)s.Temperature;
        TempLabel.Text = s.Temperature.ToString("0.0#");
        MaxTokensEntry.Text = s.MaxTokens.ToString();
        BridgeUrlEntry.Text = s.BridgeUrl;
        GitHubRepoEntry.Text = s.GitHubRepo;
        TelegramChatIdEntry.Text = s.TelegramChatId;
        PresetPicker.SelectedItem = s.ActivePreset;
    }

    void OnPresetSelected(object? sender, EventArgs e)
    {
        if (PresetPicker.SelectedItem is string name)
        {
            var keepBridge = BridgeUrlEntry.Text;
            var p = LlmPresets.All.FirstOrDefault(x => x.Name == name);
            if (p.S is not null) { Load(p.S); BridgeUrlEntry.Text = keepBridge; }
        }
    }

    void OnTempChanged(object sender, ValueChangedEventArgs e)
        => TempLabel.Text = e.NewValue.ToString("0.0#");

    LlmSettings ReadFromFields() => new()
    {
        BaseUrl = (BaseUrlEntry.Text ?? "").Trim(),
        Model = (ModelEntry.Text ?? "").Trim(),
        ApiKey = (ApiKeyEntry.Text ?? "").Trim(),
        SystemPrompt = (SystemPromptEditor.Text ?? "").Trim(),
        Temperature = (double)TempSlider.Value,
        MaxTokens = int.TryParse(MaxTokensEntry.Text, out var mt) ? mt : 1024,
        ActivePreset = PresetPicker.SelectedItem as string ?? "Свой endpoint",
        BridgeUrl = string.IsNullOrWhiteSpace(BridgeUrlEntry.Text) ? "https://192.168.0.122:8443" : BridgeUrlEntry.Text.Trim(),
        GitHubRepo = (GitHubRepoEntry.Text ?? "").Trim(),
        TelegramChatId = (TelegramChatIdEntry.Text ?? "").Trim(),
    };

    async void OnSave(object sender, EventArgs e)
    {
        var s = ReadFromFields();
        AppServices.Current = s;
        AppServices.Store.Save(s);
        await DisplayAlert("Сохранено", $"Мост: {s.BridgeUrl}\nLLM: {s.Model} · {s.BaseUrl}", "OK");
    }

    async void OnReset(object sender, EventArgs e)
    {
        bool yes = await DisplayAlert(
            "Сброс настроек",
            "Вернуть все настройки к значениям по умолчанию? История чата не тронется.",
            "Сбросить", "Отмена");
        if (!yes) return;
        var s = new LlmSettings();
        AppServices.Current = s;
        AppServices.Store.Save(s);
        Load(s);
        TestResultLabel.Text = "Настройки сброшены к значениям по умолчанию.";
        TestResultLabel.TextColor = Colors.Green;
    }

    async void OnTest(object sender, EventArgs e)
    {
        TestResultLabel.Text = "Проверяю подключение…";
        TestResultLabel.TextColor = Colors.Gray;
        var s = ReadFromFields();
        var (ok, detail) = await AppServices.Llm.TestConnectionAsync(s);
        TestResultLabel.Text = ok ? $"✅ {detail}" : $"⚠️ {detail}";
        TestResultLabel.TextColor = ok ? Colors.Green : Colors.OrangeRed;
    }

    async void OnCheckUpdate(object sender, EventArgs e)
    {
        var repo = (GitHubRepoEntry.Text ?? "").Trim();
        if (string.IsNullOrWhiteSpace(repo) || !repo.Contains('/'))
        {
            UpdateResultLabel.Text = "Укажи репозиторий в формате owner/repo.";
            UpdateResultLabel.TextColor = Colors.OrangeRed;
            return;
        }

        UpdateResultLabel.Text = "Проверяю обновления…";
        UpdateResultLabel.TextColor = Colors.Gray;
        var info = await UpdateService.CheckLatestAsync(repo);
        if (info is null || !info.HasUpdate)
        {
            UpdateResultLabel.Text = $"Не нашёл релизов для {repo}.";
            UpdateResultLabel.TextColor = Colors.OrangeRed;
            return;
        }

        var firstNote = (info.Notes ?? "").Split('\n').FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))?.Trim() ?? "";
        UpdateResultLabel.Text = $"Последний релиз: {info.Version}" + (firstNote.Length > 0 ? $"\n{firstNote}" : "");
        UpdateResultLabel.TextColor = Colors.Green;

        // Open the release page so the APK can be downloaded/sideloaded.
        await Browser.OpenAsync($"https://github.com/{repo}/releases/latest", BrowserLaunchMode.SystemPreferred);
    }
}