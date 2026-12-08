using LLMCompanion.Services;

namespace LLMCompanion;

public partial class SupportPage : ContentPage
{
    public SupportPage()
    {
        InitializeComponent();
        KindPicker.ItemsSource = new[] { "Баг", "Замечание", "Пожелание" };
        KindPicker.SelectedIndex = 0;
    }

    async void OnSend(object sender, EventArgs e)
    {
        var chatId = (AppServices.Current.TelegramChatId ?? "").Trim();
        var kind = KindPicker.SelectedItem as string ?? "Замечание";
        var text = (FeedbackEditor.Text ?? "").Trim();

        ResultLabel.Text = "Отправляю…";
        ResultLabel.TextColor = Colors.Gray;
        var (ok, msg) = await SupportService.SendFeedbackAsync(chatId, kind, text);
        ResultLabel.Text = msg;
        ResultLabel.TextColor = ok ? Colors.Green : Colors.OrangeRed;
        if (ok) FeedbackEditor.Text = "";
    }

    async void OnOpenBot(object sender, EventArgs e)
        => await Browser.OpenAsync("https://t.me/CupOfJoyness_OpenClaw_bot", BrowserLaunchMode.SystemPreferred);
}