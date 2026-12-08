using System.Collections.ObjectModel;
using LLMCompanion.Models;
using LLMCompanion.Services;

namespace LLMCompanion;

public partial class ChatPage : ContentPage
{
    readonly ObservableCollection<ChatMessage> Messages = new();
    bool busy;

    public ChatPage()
    {
        InitializeComponent();
        ChatList.ItemsSource = Messages;
        RefreshHeader();
        var saved = ChatHistoryStore.Load();
        if (saved.Count > 0)
            foreach (var m in saved) Messages.Add(m);
        else
            Messages.Add(ChatMessage.Assistant(
                "Привет! Я LLM-компаньон. Спроси что угодно — ответит настроенная LLM " +
                "(вкладка «Настройки» — Bonsai 2.5, FreeLLM или свой endpoint)."));
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        RefreshHeader();
    }

    void RefreshHeader()
    {
        var s = AppServices.Current;
        ModelLabel.Text = string.IsNullOrWhiteSpace(s.Model) ? "LLM (модель не задана)" : s.Model;
        EndpointLabel.Text = s.BaseUrl;
    }

    async void OnSend(object sender, EventArgs e)
    {
        var text = InputEditor.Text?.Trim();
        if (string.IsNullOrEmpty(text) || busy) return;

        busy = true;
        SendBtn.IsEnabled = false;
        InputEditor.Text = "";

        Messages.Add(ChatMessage.User(text));
        Persist();
        var assistant = ChatMessage.Assistant("");
        Messages.Add(assistant);
        ScrollToBottom();

        // Built-in command: latest APK version (no LLM call).
        if (IsApkCommand(text))
        {
            assistant.Content = await GetApkVersionAsync();
            busy = false;
            SendBtn.IsEnabled = true;
            ScrollToBottom();
            return;
        }

        var settings = AppServices.Current;
        var opts = new LlmChatOptions(settings.SystemPrompt, settings.Temperature, settings.MaxTokens);
        try
        {
            await AppServices.Llm.StreamChatAsync(text, settings, opts, token =>
            {
                MainThread.BeginInvokeOnMainThread(() => assistant.Content += token);
            });
        }
        catch (Exception ex)
        {
            assistant.Content = $"⚠️ {ex.Message}";
        }
        finally
        {
            busy = false;
            SendBtn.IsEnabled = true;
            Persist();
            ScrollToBottom();
        }
    }

    static bool IsApkCommand(string text)
    {
        var t = text.Trim().ToLowerInvariant();
        return t is "/apk" or "/version" or "/release" or "apk" or "версия"
            or "версия apk" or "актуальная версия" or "обновление" or "обновления"
            or "апдейт" or "апдейт apk";
    }

    async Task<string> GetApkVersionAsync()
    {
        var repo = (AppServices.Current.GitHubRepo ?? "").Trim();
        if (string.IsNullOrWhiteSpace(repo))
            return "⚠️ Укажи репозиторий в Настройках → «Обновление через GitHub» (формат owner/repo), чтобы проверять версию APK.";
        try
        {
            var info = await UpdateService.CheckLatestAsync(repo);
            if (info is null)
                return $"⚠️ Не нашёл релизов для {repo}.";
            var note = (info.Notes ?? "").Split('\n').FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))?.Trim() ?? "";
            var head = info.HasUpdate
                ? $"📦 Актуальная версия APK: {info.Version}"
                : $"📦 Последняя версия APK: {info.Version} — у тебя уже актуально.";
            return head + (note.Length > 0 ? $"\n{note}" : "") + $"\n\nСкачать: https://github.com/{repo}/releases/latest";
        }
        catch (Exception ex)
        {
            return $"⚠️ Ошибка проверки версии: {ex.Message}";
        }
    }

    void OnClear(object sender, EventArgs e)
    {
        Messages.Clear();
        Messages.Add(ChatMessage.Assistant("Чат очищен. Задай вопрос — LLM ответит."));
        Persist();
    }

    void Persist() => ChatHistoryStore.Save(Messages);

    void ScrollToBottom() => MainThread.BeginInvokeOnMainThread(async () =>
    {
        await Task.Delay(60);
        if (Messages.Count > 0)
            ChatList.ScrollTo(Messages.Count - 1, ScrollToPosition.End, animate: false);
    });
}