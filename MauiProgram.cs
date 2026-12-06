using Microsoft.Extensions.Logging;
using LLMCompanion.Services;

namespace LLMCompanion;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

#if DEBUG
		builder.Logging.AddDebug();
#endif

		// Init the tiny service locator used by the pages.
		AppServices.Store = new LlmSettingsStore();
		AppServices.Current = AppServices.Store.Load();
		AppServices.Llm = new OpenAiLlmClient();

		return builder.Build();
	}
}