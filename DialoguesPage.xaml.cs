namespace LLMCompanion;

public partial class DialoguesPage : ContentPage
{
    public DialoguesPage()
    {
        InitializeComponent();
        _ = RefreshAsync();
    }

    async void OnRefresh(object sender, EventArgs e) => await RefreshAsync();

    async Task RefreshAsync()
    {
        RefreshBtn.IsEnabled = false;
        var s = await Services.BridgeClient.FetchAsync(AppServices.Current.BridgeUrl);
        RefreshBtn.IsEnabled = true;

        if (s is null)
        {
            ModeLabel.Text = "мост недоступен";
            LogLabel.Text = FailuresLabel.Text = FramesLabel.Text = ContextLabel.Text = RoutingLabel.Text = "—";
            return;
        }

        ModeLabel.Text = s.Mode == "hybrid" ? "hybrid — ответы через LLM" : "observe — ответы Яндекса";
        LogLabel.Text = s.ConversationLogEnabled ? "включён" : "выключен";
        FailuresLabel.Text = s.ConversationLogFailures.ToString();
        FramesLabel.Text = $"{s.ClientFrames} → {s.ServerFrames}";
        ContextLabel.Text = s.DialogueContextEnabled ? "включён" : "выключен";
        RoutingLabel.Text = $"{s.RoutingDefaultRoute} · правил: {s.RoutingRules} · классификатор: {(s.RoutingClassifierEnabled ? "вкл" : "выкл")}";
    }
}