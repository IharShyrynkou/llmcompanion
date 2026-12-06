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
        if (Messages.Count == 0)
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
        var assistant = ChatMessage.Assistant("");
        Messages.Add(assistant);
        ScrollToBottom();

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
            ScrollToBottom();
        }
    }

    void OnClear(object sender, EventArgs e)
    {
        Messages.Clear();
        Messages.Add(ChatMessage.Assistant("Чат очищен. Задай вопрос — LLM ответит."));
    }

    void ScrollToBottom() => MainThread.BeginInvokeOnMainThread(async () =>
    {
        await Task.Delay(60);
        if (Messages.Count > 0)
            ChatList.ScrollTo(Messages.Count - 1, ScrollToPosition.End, animate: false);
    });
}