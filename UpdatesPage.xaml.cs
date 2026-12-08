using LLMCompanion.Services;

namespace LLMCompanion;

public partial class UpdatesPage : ContentPage
{
    UpdateInfo? _latest;

    public UpdatesPage()
    {
        InitializeComponent();
        var v = typeof(UpdatesPage).Assembly.GetName().Version;
        CurrentVersionLabel.Text = v is null
            ? "Текущая версия приложения: —"
            : $"Текущая версия приложения: {v.Major}.{v.Minor}.{v.Build}";
    }

    async void OnCheck(object sender, EventArgs e)
    {
        CheckBtn.IsEnabled = false;
        StatusLabel.Text = "Проверяю обновления…";

        var repo = (AppServices.Current.GitHubRepo ?? "").Trim();
        if (string.IsNullOrWhiteSpace(repo)) repo = "IharShyrynkou/llmcompanion";

        UpdateInfo? info = null;
        try { info = await UpdateService.CheckLatestAsync(repo); }
        catch { /* surfaced below */ }

        CheckBtn.IsEnabled = true;

        if (info is null)
        {
            StatusLabel.Text = "⚠️ Не удалось проверить обновления. Укажи репозиторий в Настройках → «Обновление через GitHub» (формат owner/repo).";
            return;
        }

        _latest = info;
        var note = FirstLine(info.Notes);
        var head = $"Актуальная версия: {info.Version}";
        var tail = info.HasUpdate
            ? "✅ Есть обновление — нажимай «Скачать»."
            : "✨ У тебя уже актуальная версия.";
        StatusLabel.Text = string.IsNullOrEmpty(note) ? $"{head}\n{tail}" : $"{head}\n{note}\n{tail}";
        DownloadBtn.IsEnabled = true;
    }

    async void OnDownload(object sender, EventArgs e)
    {
        var url = !string.IsNullOrEmpty(_latest?.DownloadUrl)
            ? _latest!.DownloadUrl
            : "https://github.com/IharShyrynkou/llmcompanion/releases/latest";
        try { await Browser.OpenAsync(url, BrowserLaunchMode.SystemPreferred); }
        catch
        {
            await Browser.OpenAsync("https://github.com/IharShyrynkou/llmcompanion/releases", BrowserLaunchMode.SystemPreferred);
        }
    }

    static string FirstLine(string s) =>
        (s ?? "").Split('\n').FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))?.Trim() ?? "";
}