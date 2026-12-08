using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LLMCompanion;

public class ServiceStatus : INotifyPropertyChanged
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";

    private bool _isUp;
    public bool IsUp
    {
        get => _isUp;
        set { _isUp = value; OnPropertyChanged(); OnPropertyChanged(nameof(DotColor)); OnPropertyChanged(nameof(StatusText)); }
    }

    public bool Checked { get; set; }

    public Microsoft.Maui.Graphics.Color DotColor => !Checked
        ? Microsoft.Maui.Graphics.Color.FromArgb("#8A8F9C")
        : (IsUp ? Microsoft.Maui.Graphics.Color.FromArgb("#3FB56B") : Microsoft.Maui.Graphics.Color.FromArgb("#E5484D"));
    public string StatusText => !Checked ? "не проверялся" : (IsUp ? "доступен" : "не отвечает");

    public event PropertyChangedEventHandler? PropertyChanged;
    void OnPropertyChanged([CallerMemberName] string? n = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

public partial class StatusPage : ContentPage
{
    public StatusPage()
    {
        InitializeComponent();
        LlmEndpointLabel.Text = AppServices.Current.BaseUrl;
        BridgeUrlLabel.Text = $"Адрес моста: {AppServices.Current.BridgeUrl}";
        RenderBridgeLog();
        _ = RefreshBridgeAsync();
        _ = RunLlmTestAsync();
        _ = RunNetDiagAsync();
        _ = LoadBridgeAdminAsync();
        _ = LoadMusicStatusAsync();
        _ = LoadMusicNowAsync();
        _ = AutoRefreshLoopAsync();
    }

    bool _airplayOn;
    Services.MusicNow? _musicNow;

    async Task LoadMusicStatusAsync()
    {
        if (!MusicCardFrame.IsVisible) return;
        var (msg, enabled, playing, state, err) = await Services.BridgeAdminClient.ControlAirPlayAsync(AppServices.Current.BridgeUrl, "status");
        if (err is not null)
        {
            MusicStatusLabel.Text = err switch
            {
                "AirPlay is unavailable" => "Музыка: пульт работает в режиме hybrid — выберите Режим → hybrid в «Управлении мостом» и нажмите «Перезапуск моста»",
                "AirPlay has no connected sender" => "Музыка: подключите AirPlay-колонку или устройство (iPhone/iPad/Mac) — в списке AirPlay выберите «QuasarBridge-VM AirPlay», и кнопки пульта заработают",
                _ when err.StartsWith("AirPlay control failed", StringComparison.Ordinal) => "Музыка: мост принял команду, но подключённого AirPlay-устройства нет — нажмите «▶ AirPlay вкл», затем подключите колонку или устройство с AirPlay (в списке AirPlay выберите «QuasarBridge-VM AirPlay»)",
                _ => $"Музыка: пульт недоступен ({err})",
            };
            return;
        }
        _airplayOn = enabled && state.Equals("running", StringComparison.OrdinalIgnoreCase);
        AirPlayToggleBtn.Text = _airplayOn ? "⏹ AirPlay выкл" : "▶ AirPlay вкл";
        MusicPauseBtn.Text = playing ? "⏸ Пауза" : "▶ Продолжить";
        MusicStatusLabel.Text = enabled ? msg : "Музыка: AirPlay-приёмник выключен в конфиге моста";
    }

    async void OnMusicAction(object sender, EventArgs e)
    {
        bool airplay = ReferenceEquals(sender, AirPlayToggleBtn)
            || ReferenceEquals(sender, MusicVolDownBtn)
            || ReferenceEquals(sender, MusicVolUpBtn);
        string action = ReferenceEquals(sender, MusicPrevBtn) ? "previous"
            : ReferenceEquals(sender, MusicNextBtn) ? "next"
            : ReferenceEquals(sender, MusicRestartBtn) ? "restart"
            : ReferenceEquals(sender, MusicStopBtn) ? "stop"
            : ReferenceEquals(sender, MusicPauseBtn) ? (_musicPaused ? "resume" : "pause")
            : ReferenceEquals(sender, MusicVolDownBtn) ? "volume_down"
            : ReferenceEquals(sender, MusicVolUpBtn) ? "volume_up"
            : ReferenceEquals(sender, AirPlayToggleBtn) ? (_airplayOn ? "stop" : "start")
            : "";
        if (action == "") return;
        if (ReferenceEquals(sender, MusicPauseBtn)) _musicPaused = !_musicPaused;
        MusicStatusLabel.Text = "Музыка: …";
        if (airplay)
        {
            var (msg, enabled, playing, state, err) = await Services.BridgeAdminClient.ControlAirPlayAsync(AppServices.Current.BridgeUrl, action);
            if (err is not null) { MusicStatusLabel.Text = $"Музыка: AirPlay — {err}"; return; }
            _airplayOn = enabled && state.Equals("running", StringComparison.OrdinalIgnoreCase);
            AirPlayToggleBtn.Text = _airplayOn ? "⏹ AirPlay выкл" : "▶ AirPlay вкл";
            MusicPauseBtn.Text = playing ? "⏸ Пауза" : "▶ Продолжить";
            MusicStatusLabel.Text = $"Музыка: {msg}";
            Services.BridgeLogStore.Add("bridge", $"музыка {action}: {msg}");
            RenderBridgeLog();
            return;
        }
        var (mmsg, now, merr) = await Services.BridgeAdminClient.PostMusicAsync(AppServices.Current.BridgeUrl, action);
        if (merr is not null)
        {
            MusicStatusLabel.Text = $"Музыка: ошибка ({merr})";
            Services.BridgeLogStore.Add("bridge", $"музыка {action}: ошибка {merr}");
            RenderBridgeLog();
            return;
        }
        if (now is not null) RenderMusicNow(now);
        MusicStatusLabel.Text = $"Музыка: {mmsg}";
        Services.BridgeLogStore.Add("bridge", $"музыка {action}: {mmsg}");
        RenderBridgeLog();
    }

    async Task LoadMusicNowAsync()
    {
        if (!MusicCardFrame.IsVisible) return;
        var (now, err) = await Services.BridgeAdminClient.GetMusicAsync(AppServices.Current.BridgeUrl);
        if (err is not null)
        {
            MusicStateLabel.Text = $"Мост музыки недоступен ({err})";
            return;
        }
        if (now is not null) RenderMusicNow(now);
    }

    void RenderMusicNow(Services.MusicNow now)
    {
        _musicNow = now;
        MusicNowLabel.Text = string.IsNullOrWhiteSpace(now.Title)
            ? "Сейчас играет: — (скажи Алисе «включи музыку» — очередь появится здесь)"
            : $"Сейчас играет: {now.Title}";
        var offset = now.OffsetKnown ? $" · {FmtOffset(now.OffsetMs)}" : "";
        MusicStateLabel.Text = now.Paused ? $"⏸ Пауза{offset}"
            : now.Playing ? $"▶ Играет{offset}"
            : now.PlayerState != "" ? now.PlayerState : "ожидает колонки";
        MusicQueueLabel.Text = now.Queue.Count == 0
            ? ""
            : "Очередь: " + string.Join(" · ", now.Queue.Select((t, i) => $"{i + 1}. {t.Title}").Take(6));
        MusicPauseBtn.Text = now.Paused ? "▶ Продолжить" : "⏸ Пауза";
        MusicLikeBtn.Text = now.Title != "" && Services.LikeStore.Contains(now.Title)
            ? "♥ Лайк (трек лайкнут)" : "♡ Лайк треку";
    }

    async void OnMusicLike(object sender, EventArgs e)
    {
        var title = _musicNow?.Title ?? "";
        if (string.IsNullOrWhiteSpace(title))
        {
            MusicStatusLabel.Text = "Музыка: лайк появится, когда заиграет трек (скажи Алисе «включи музыку»)";
            return;
        }
        var liked = Services.LikeStore.Toggle(title);
        MusicLikeBtn.Text = liked ? "♥ Лайк (трек лайкнут)" : "♡ Лайк треку";
        MusicStatusLabel.Text = liked ? $"♥ Лайк: {title}" : $"♡ Убран лайк: {title}";
        Services.BridgeLogStore.Add("bridge", $"музыка лайк {(liked ? "поставлен" : "убран")}: {title}");
        RenderBridgeLog();
    }

    static string FmtOffset(long ms) => $"{ms / 60000}:{ms / 1000 % 60:00}";

    bool _musicPaused;

    bool _adminLoading;

    async Task LoadBridgeAdminAsync()
    {
        var (doc, err) = await Services.BridgeAdminClient.GetConfigAsync(AppServices.Current.BridgeUrl);
        if (doc is null)
        {
            AdminStatusLabel.Text = $"Конфигурация моста недоступна ({err})";
            return;
        }
        _adminLoading = true;
        try
        {
            var values = new Dictionary<string, string>();
            if (doc.RootElement.TryGetProperty("settings", out var settings) && settings.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                foreach (var s in settings.EnumerateArray())
                {
                    var path = s.TryGetProperty("path", out var p) ? p.GetString() ?? "" : "";
                    if (path == "") continue;
                    values[path] = s.TryGetProperty("effective", out var e) ? e.GetRawText() : "";
                }
            }
            string Pick(string path, string fallback) =>
                values.TryGetValue(path, out var v) && v.Trim('"') != "" ? v.Trim('"') : fallback;
            bool Flag(string path, bool fallback) =>
                values.TryGetValue(path, out var v) ? v == "true" : fallback;

            ModePicker.SelectedItem = Pick("mode", "observe");
            RoutePicker.SelectedItem = Pick("routing.default_route", "classify");
            SwitchLog.IsToggled = Flag("conversation_log.enabled", true);
            SwitchContext.IsToggled = Flag("dialogue_context.enabled", false);
            SwitchListen.IsToggled = Flag("listen_after_reply", false);
            SwitchProgress.IsToggled = Flag("local_progress.enabled", true);
            SwitchWeb.IsToggled = Flag("assistant_tools.web", true);

            var restart = doc.RootElement.TryGetProperty("restart_required", out var rr) && rr.ValueKind == System.Text.Json.JsonValueKind.True;
            AdminStatusLabel.Text = restart
                ? "Конфигурация загружена · ⚠️ есть изменения, ожидающие перезапуска моста"
                : "Конфигурация загружена · все настройки активны";
        }
        finally
        {
            _adminLoading = false;
        }
    }

    async Task PostAdminChangeAsync(string changesJson)
    {
        AdminStatusLabel.Text = "Сохраняю в конфиг моста…";
        var (status, err) = await Services.BridgeAdminClient.PostChangesAsync(AppServices.Current.BridgeUrl, changesJson);
        AdminStatusLabel.Text = err is null ? $"Мост: {status}" : $"Ошибка сохранения: {err}";
        Services.BridgeLogStore.Add("bridge", $"конфиг моста: {(err ?? status)}");
        RenderBridgeLog();
    }

    async void OnAdminSwitchToggled(object sender, ToggledEventArgs e)
    {
        if (_adminLoading) return;
        var path = ReferenceEquals(sender, SwitchLog) ? "conversation_log.enabled"
            : ReferenceEquals(sender, SwitchContext) ? "dialogue_context.enabled"
            : ReferenceEquals(sender, SwitchListen) ? "listen_after_reply"
            : ReferenceEquals(sender, SwitchProgress) ? "local_progress.enabled"
            : ReferenceEquals(sender, SwitchWeb) ? "assistant_tools.web"
            : "";
        if (path == "") return;
        await PostAdminChangeAsync($"{{\"changes\":{{\"{path}\":{(e.Value ? "true" : "false")}}}}}");
    }

    async void OnAdminPickerChanged(object sender, EventArgs e)
    {
        if (_adminLoading) return;
        var (path, value) = ReferenceEquals(sender, ModePicker)
            ? ("mode", ModePicker.SelectedItem as string ?? "")
            : ("routing.default_route", RoutePicker.SelectedItem as string ?? "");
        if (value == "") return;
        await PostAdminChangeAsync($"{{\"changes\":{{\"{path}\":\"{value}\"}}}}");
    }

    async void OnApplyReload(object sender, EventArgs e) => await ApplyBridgeActionAsync("reload");

    async void OnApplyRestart(object sender, EventArgs e) => await ApplyBridgeActionAsync("restart");

    async Task ApplyBridgeActionAsync(string action)
    {
        ApplyReloadBtn.IsEnabled = ApplyRestartBtn.IsEnabled = false;
        AdminStatusLabel.Text = action == "restart" ? "Перезапускаю мост…" : "Применяю конфигурацию…";
        var (status, err) = await Services.BridgeAdminClient.ApplyAsync(AppServices.Current.BridgeUrl, action);
        ApplyReloadBtn.IsEnabled = ApplyRestartBtn.IsEnabled = true;
        AdminStatusLabel.Text = err is null ? $"Мост: {status}" : $"Ошибка применения: {err}";
        Services.BridgeLogStore.Add("bridge", $"apply {action}: {(err ?? status)}");
        RenderBridgeLog();
        if (err is null) await Task.Delay(1500);
        await RefreshBridgeAsync();
    }

    async Task RunNetDiagAsync()
    {
        var sb = new System.Text.StringBuilder();
#if ANDROID
        try
        {
            var cm = (Android.Net.ConnectivityManager)Android.App.Application.Context
                .GetSystemService(Android.Content.Context.ConnectivityService);
            sb.AppendLine($"Активная сеть: {cm?.ActiveNetworkInfo?.Type}");
        }
        catch (Exception ex) { sb.AppendLine($"Сеть: {ex.Message}"); }
#endif
        NetDiagLabel.Text = sb.ToString();
        var targets = new (string Name, string Host, int Port)[]
        {
            ("LLM 192.168.0.176:8080", "192.168.0.176", 8080),
            ("Bridge 192.168.0.122:8443", "192.168.0.122", 8443),
            ("Gateway 192.168.0.1:80", "192.168.0.1", 80),
            ("GitHub api.github.com:443", "api.github.com", 443),
        };
        foreach (var t in targets)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string res;
            try
            {
                using var tcp = new System.Net.Sockets.TcpClient();
                var connect = tcp.ConnectAsync(t.Host, t.Port);
                var done = await Task.WhenAny(connect, Task.Delay(TimeSpan.FromSeconds(4)));
                res = (done == connect && tcp.Connected)
                    ? $"OK {sw.ElapsedMilliseconds} ms"
                    : $"TIMEOUT 4s ({sw.ElapsedMilliseconds} ms)";
            }
            catch (Exception ex) { res = $"ERR {ex.GetType().Name}: {ex.Message}"; }
            sb.AppendLine($"{t.Name}: {res}");
            Services.BridgeLogStore.Add("net", $"диагностика · {t.Name}: {res}");
            NetDiagLabel.Text = sb.ToString();
        }
    }

    async Task AutoRefreshLoopAsync()
    {
        while (true)
        {
            await Task.Delay(TimeSpan.FromSeconds(60));
            try { await RefreshBridgeAsync(); } catch { /* keep last good state */ }
            try { await LoadMusicNowAsync(); } catch { /* keep last good music state */ }
        }
    }

    async void OnRefreshBridge(object sender, EventArgs e) => await RefreshBridgeAsync();

    async Task RefreshBridgeAsync()
    {
        BridgeRefreshBtn.IsEnabled = false;
        var (s, err) = await LLMCompanion.Services.BridgeClient.FetchAsync(AppServices.Current.BridgeUrl);
        BridgeRefreshBtn.IsEnabled = true;
        BridgeUpdatedLabel.Text = $"Обновлено в {DateTime.Now:HH:mm:ss}";
        RenderBridgeLog();

        if (s is null)
        {
            BridgeStatusLabel.Text = $"недоступен ({err})";
            BridgeModeLabel.Text = BridgeFramesLabel.Text = BridgeAirplayLabel.Text = BridgeRoutingLabel.Text = BridgeLogLabel.Text = "—";
            return;
        }

        BridgeStatusLabel.Text = s.Status == "ok" ? "жив ✅" : $"статус: {s.Status}";
        BridgeModeLabel.Text = s.Mode == "hybrid" ? "hybrid — ответы через LLM" : "observe — ответы Яндекса";
        BridgeFramesLabel.Text = $"{s.ClientFrames} → {s.ServerFrames}";
        BridgeAirplayLabel.Text = $"{(s.AirplayEnabled ? "включён" : "выключен")} · {s.AirplayState}";
        BridgeRoutingLabel.Text = $"{s.RoutingDefaultRoute} · правил: {s.RoutingRules}";
        BridgeLogLabel.Text = s.ConversationLogEnabled ? $"включён · ошибок: {s.ConversationLogFailures}" : "выключен";
    }

    async void OnTestLlm(object sender, EventArgs e) => await RunLlmTestAsync();

    async Task RunLlmTestAsync()
    {
        LlmTestResult.Text = "Проверяю…";
        LlmTestResult.TextColor = Colors.Gray;
        var (ok, detail) = await AppServices.Llm.TestConnectionAsync(AppServices.Current);
        LlmTestResult.Text = ok ? $"✅ {detail}" : $"⚠️ {detail}";
        LlmTestResult.TextColor = ok ? Colors.Green : Colors.OrangeRed;
        Services.BridgeLogStore.Add("net", $"LLM-тест: {(ok ? "OK" : "FAIL")} · {detail}");
    }

    void RenderBridgeLog()
    {
        var recent = Services.BridgeLogStore.Entries
            .Where(e => e.Category != "alice")
            .OrderByDescending(e => e.Time)
            .Take(15)
            .ToList();
        BridgeLogList.Children.Clear();
        if (recent.Count == 0)
        {
            BridgeLogList.Children.Add(new Label { Text = "журнал пуст — события появятся после первых опросов", FontSize = 12, TextColor = Colors.Gray });
            return;
        }
        foreach (var e in recent)
        {
            BridgeLogList.Children.Add(new Label
            {
                Text = $"{e.Time:HH:mm:ss} · {e.Text}",
                FontSize = 11,
                TextColor = Application.Current?.RequestedTheme == AppTheme.Dark ? Color.FromArgb("#B8C4D8") : Color.FromArgb("#5A6170"),
            });
        }
    }

    async void OnClearBridgeLog(object sender, EventArgs e)
    {
        Services.BridgeLogStore.Clear();
        RenderBridgeLog();
    }
}