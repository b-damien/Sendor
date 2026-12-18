using Microsoft.Extensions.Logging;
using Sendor.App.Services;
using Sendor.App.ViewModels;
using Sendor.App.Views;

namespace Sendor.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        MauiAppBuilder builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts((IFontCollection fonts) =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Services.AddSingleton<HttpClient>((IServiceProvider sp) =>
        {
            HttpClient client = new HttpClient
            {
                BaseAddress = new Uri("http://localhost:5180"),
                Timeout = TimeSpan.FromSeconds(5)
            };
            return client;
        });

        builder.Services.AddSingleton<SendorApiClient>();
        builder.Services.AddSingleton<ChatRealtimeService>();
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        MauiApp app = builder.Build();
        return app;
    }
}