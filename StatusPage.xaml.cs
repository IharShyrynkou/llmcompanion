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
    static readonly HttpClient Ping = new() { Timeout = TimeSpan.FromSeconds(6) };

    readonly ObservableCollection<ServiceStatus> Services = new()
    {
        new() { Name = "AdGuard Home",      Url = "http://192.168.0.200:30004" },
        new() { Name = "Home Assistant",    Url = "http://192.168.0.200:8123" },
        new() { Name = "Jellyfin",          Url = "https://jellyfin.shyrynkou.net" },
        new() { Name = "Portainer",         Url = "https://portainer.shyrynkou.net" },
        new() { Name = "TrueNAS",           Url = "https://truenas.shyrynkou.net" },
    };

    public StatusPage()
    {
        InitializeComponent();
        ServiceList.ItemsSource = Services;
        LlmEndpointLabel.Text = AppServices.Current.BaseUrl;
        _ = RefreshBridgeAsync();
    }

    async void OnRefreshBridge(object sender, EventArgs e) => await RefreshBridgeAsync();

    async Task RefreshBridgeAsync()
    {
        BridgeRefreshBtn.IsEnabled = false;
        var s = await LLMCompanion.Services.BridgeClient.FetchAsync(AppServices.Current.BridgeUrl);
        BridgeRefreshBtn.IsEnabled = true;

        if (s is null)
        {
            BridgeStatusLabel.Text = "недоступен";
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

    async void OnTestLlm(object sender, EventArgs e)
    {
        LlmTestResult.Text = "Проверяю…";
        LlmTestResult.TextColor = Colors.Gray;
        var (ok, detail) = await AppServices.Llm.TestConnectionAsync(AppServices.Current);
        LlmTestResult.Text = ok ? $"✅ {detail}" : $"⚠️ {detail}";
        LlmTestResult.TextColor = ok ? Colors.Green : Colors.OrangeRed;
    }

    async void OnCheckAll(object sender, EventArgs e)
    {
        CheckAllBtn.IsEnabled = false;
        foreach (var s in Services)
        {
            s.IsUp = await ProbeAsync(s.Url);
            s.Checked = true;
        }
        CheckAllBtn.IsEnabled = true;
    }

    async void OnOpenService(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: ServiceStatus s } && !string.IsNullOrWhiteSpace(s.Url))
            await Browser.OpenAsync(s.Url, BrowserLaunchMode.SystemPreferred);
    }

    static async Task<bool> ProbeAsync(string url)
    {
        try
        {
            using var resp = await Ping.GetAsync(url);
            return true; // any HTTP response = reachable
        }
        catch { return false; }
    }
}