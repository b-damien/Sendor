using Microsoft.AspNetCore.Builder;
using Sendor.ApiService;

namespace Sendor.ApiService;

public class ApiHostWorker(ILogger<ApiHostWorker> logger) : BackgroundService
{
    private WebApplication? _webApp;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Démarrage de l'API Sendor sur http://localhost:5180...");
        _webApp = SendorApiProgram.CreateWebApplication([]);
        await _webApp.RunAsync("http://localhost:5180");
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_webApp is not null)
        {
            await _webApp.StopAsync(cancellationToken);
            await _webApp.DisposeAsync();
        }
        await base.StopAsync(cancellationToken);
    }
}