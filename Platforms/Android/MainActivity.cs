using Android.App;
using Android.Content.PM;
using Android.OS;

namespace LLMCompanion;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        // Android 16 (API 36+) gates local-network access behind a runtime permission:
        // without it LAN sockets time out while the internet keeps working. Request it
        // once at startup; on older Android the unknown permission is auto-granted silently.
        RequestPermissions(new[] { "android.permission.ACCESS_LOCAL_NETWORK" }, 42);
    }
}
