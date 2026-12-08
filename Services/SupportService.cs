using System.Text;
using System.Text.Json;

namespace LLMCompanion.Services;

/// <summary>Sends user feedback from the «Поддержка» tab to the support Telegram bot (OpenClaw_bot).</summary>
public static class SupportService
{
    // Personal support bot token (OpenClaw_bot) — baked in for the homelab sideload.
    const string BotToken = "8286697172:AAE22_eiNoWheGrpDVTsl79mJ8j7GpozWoU";

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };

    public static async Task<(bool ok, string message)> SendFeedbackAsync(string chatId, string kind, string text)
    {
        if (string.IsNullOrWhiteSpace(chatId))
            return (false, "Укажи Telegram chat ID в настройках (напиши боту, потом скопируй ID).");
        if (string.IsNullOrWhiteSpace(text))
            return (false, "Сообщение пустое.");

        var emoji = kind switch { "Баг" => "🐞", "Пожелание" => "✨", _ => "💡" };
        var msg = $"{emoji} [{kind}] {text}\n\n— из приложения LLMCompanion";

        var payload = JsonSerializer.Serialize(new { chat_id = chatId, text = msg });
        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        try
        {
            var resp = await Http.PostAsync($"https://api.telegram.org/bot{BotToken}/sendMessage", content);
            if (resp.IsSuccessStatusCode)
                return (true, "Отправлено в техподдержку ✅");
            var body = await resp.Content.ReadAsStringAsync();
            return (false, $"Telegram {(int)resp.StatusCode}: {body}");
        }
        catch (Exception ex)
        {
            return (false, "Ошибка отправки: " + ex.Message);
        }
    }
}