using Microsoft.Extensions.DependencyInjection;

namespace LLMCompanion;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
#if ANDROID
		// Best effort: pin the process to Wi-Fi when available, so homelab sockets
		// never land on the cellular interface (ColorOS devices otherwise hang LAN TCP).
		try
		{
			var ctx = Android.App.Application.Context;
			var cm = (Android.Net.ConnectivityManager)ctx.GetSystemService(Android.Content.Context.ConnectivityService);
			Android.Net.Network? wifi = null;
			foreach (var n in cm.GetAllNetworks())
			{
				var info = cm.GetNetworkInfo(n);
				if (info != null && info.IsAvailable && info.Type.ToString() == "Wifi")
				{
					wifi = n;
					break;
				}
			}
			if (wifi != null) cm.BindProcessToNetwork(wifi);
		}
		catch { /* keep default routing if binding is unsupported */ }
#endif
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(new AppShell());
	}
}