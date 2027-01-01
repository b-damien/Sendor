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
            .UseMauiApp<App>();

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