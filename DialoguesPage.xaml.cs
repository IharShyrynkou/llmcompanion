namespace LLMCompanion;

public partial class DialoguesPage : ContentPage
{
    int _lastClient = -1, _lastServer = -1;
    string? _lastMode;

    static readonly HttpClient DialogsHttp = new() { Timeout = TimeSpan.FromSeconds(8) };

    public DialoguesPage()
    {
        InitializeComponent();
        RenderAliceLog();
        _ = FetchDialogsAsync();
        _ = RefreshAsync();
    }

    async void OnRefresh(object sender, EventArgs e)
    {
        await RefreshAsync();
        await FetchDialogsAsync();
    }

    async Task RefreshAsync()
    {
        RefreshBtn.IsEnabled = false;
        var (s, err) = await Services.BridgeClient.FetchAsync(AppServices.Current.BridgeUrl);
        RefreshBtn.IsEnabled = true;

        if (s is null)
        {
            ModeLabel.Text = $"мост недоступен ({err})";
            LogLabel.Text = FailuresLabel.Text = FramesLabel.Text = ContextLabel.Text = RoutingLabel.Text = "—";
            return;
        }

        ModeLabel.Text = s.Mode == "hybrid" ? "hybrid — ответы через LLM" : "observe — ответы Яндекса";
        LogLabel.Text = s.ConversationLogEnabled ? "включён" : "выключен";
        FailuresLabel.Text = s.ConversationLogFailures.ToString();
        FramesLabel.Text = $"{s.ClientFrames} → {s.ServerFrames}";
        ContextLabel.Text = s.DialogueContextEnabled ? "включён" : "выключен";
        RoutingLabel.Text = $"{s.RoutingDefaultRoute} · правил: {s.RoutingRules} · классификатор: {(s.RoutingClassifierEnabled ? "вкл" : "выкл")}";

        if (_lastClient == -1)
        {
            _lastClient = s.ClientFrames; _lastServer = s.ServerFrames; _lastMode = s.Mode;
            Services.BridgeLogStore.Add("alice", $"журнал начат: кадры {s.ClientFrames}→{s.ServerFrames}, режим {s.Mode}");
        }
        else if (s.ClientFrames != _lastClient || s.ServerFrames != _lastServer || s.Mode != _lastMode)
        {
            var dc = s.ClientFrames - _lastClient;
            var ds = s.ServerFrames - _lastServer;
            var modeChange = s.Mode != _lastMode ? $" · режим {_lastMode}→{s.Mode}" : "";
            Services.BridgeLogStore.Add("alice", $"Алиса: +{dc} кадров голос → +{ds} ответов{modeChange}");
            _lastClient = s.ClientFrames; _lastServer = s.ServerFrames; _lastMode = s.Mode;
        }
        RenderAliceLog();
    }

    void RenderAliceLog()
    {
        var recent = Services.BridgeLogStore.Entries
            .Where(e => e.Category == "alice")
            .OrderByDescending(e => e.Time)
            .Take(12)
            .ToList();
        AliceLogList.Children.Clear();
        if (recent.Count == 0)
        {
            AliceLogList.Children.Add(new Label { Text = "журнал пуст — появится после первого обновления", FontSize = 12, TextColor = Colors.Gray });
            return;
        }
        foreach (var e in recent)
        {
            AliceLogList.Children.Add(new Label
            {
                Text = $"{e.Time:HH:mm:ss} · {e.Text}",
                FontSize = 11,
                TextColor = Application.Current?.RequestedTheme == AppTheme.Dark ? Color.FromArgb("#B8C4D8") : Color.FromArgb("#5A6170"),
            });
        }
    }

    async Task FetchDialogsAsync()
    {
        try
        {
            var host = new Uri(AppServices.Current.BridgeUrl).Host;
            var json = await DialogsHttp.GetStringAsync($"http://{host}:2704/diagnostics/api/history?limit=20");
            RenderDialogs(json);
        }
        catch (Exception ex)
        {
            DialogsList.Children.Clear();
            DialogsList.Children.Add(new Label { Text = $"API диалогов недоступен ({ex.Message})", FontSize = 12, TextColor = Colors.Gray });
        }
    }

    void RenderDialogs(string json)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != System.Text.Json.JsonValueKind.Array)
        {
            DialogsList.Children.Clear();
            DialogsList.Children.Add(new Label { Text = "API диалогов вернул неожиданный ответ", FontSize = 12, TextColor = Colors.Gray });
            return;
        }
        var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
        DialogsList.Children.Clear();
        if (items.GetArrayLength() == 0)
        {
            DialogsList.Children.Add(new Label { Text = "диалогов пока нет", FontSize = 12, TextColor = Colors.Gray });
            return;
        }
        foreach (var it in items.EnumerateArray())
        {
            var time = it.TryGetProperty("time", out var t) && DateTime.TryParse(t.GetString(), out var dt) ? dt.ToLocalTime() : (DateTime?)null;
            var query = it.TryGetProperty("query", out var q) ? q.GetString() ?? "" : "";
            var answer = it.TryGetProperty("answer", out var a) ? a.GetString() ?? "" : "";
            var route = it.TryGetProperty("route", out var r) ? r.GetString() ?? "" : "";
            var status = it.TryGetProperty("status", out var s) ? s.GetString() : null;
            var speaker = it.TryGetProperty("speaker", out var sp) && !string.IsNullOrWhiteSpace(sp.GetString()) ? sp.GetString()! : "Вы";
            if (speaker == "Вы")
            {
                // Fallback for turns logged before the bridge tracked speakers:
                // Alice's enrollment greeting names the speaker («познакомиться с вами, X»).
                var m = System.Text.RegularExpressions.Regex.Match(answer, @"(?:вас зовут|познакомиться с вами)\s+([А-ЯЁа-яёA-Za-z][А-ЯЁа-яёA-Za-z\-]{1,29})");
                if (m.Success) speaker = m.Groups[1].Value;
            }

            var block = new VerticalStackLayout { Spacing = 2 };
            block.Children.Add(new Label
            {
                Text = $"{time:HH:mm} · {route}",
                FontSize = 11,
                TextColor = dark ? Color.FromArgb("#8A8F9C") : Color.FromArgb("#8A8F9C"),
            });
            block.Children.Add(new Label
            {
                Text = $"{speaker}: {query}",
                FontSize = 13,
                FontAttributes = FontAttributes.Bold,
                TextColor = dark ? Color.FromArgb("#E8EAF0") : Color.FromArgb("#222"),
                LineBreakMode = LineBreakMode.WordWrap,
            });
            var answerText = string.IsNullOrWhiteSpace(answer)
                ? (status == "no_answer" ? "Алиса: — ответа не было" : "Алиса: —")
                : $"Алиса: {answer.Trim()}";
            block.Children.Add(new Label
            {
                Text = answerText,
                FontSize = 12,
                TextColor = dark ? Color.FromArgb("#B8C4D8") : Color.FromArgb("#5A6170"),
                LineBreakMode = LineBreakMode.WordWrap,
            });
            DialogsList.Children.Add(block);
        }
    }
}