using Microsoft.AspNetCore.Builder;

namespace Sendor.ApiService;


// ILogger : interface .NET pour écrire des logs.
public class ApiHostWorker(ILogger<ApiHostWorker> logger) : BackgroundService
{
    // Le ? null tant que api non on 
    private WebApplication? _webApp;

    // override remplace la méthode prévue par BackgroundService par la nôtre.
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Démarrage de l'API Sendor sur http://localhost:5180...");
        // Construit l'API définie dans Sendor.API/Program.cs (contentRoot = dossier où lire appsettings.json).
        _webApp = SendorApiProgram.CreateWebApplication([$"--contentRoot={AppContext.BaseDirectory}"]);
        // Lance l'API et attend ici jusqu'à son arrêt.
        await _webApp.RunAsync("http://localhost:5180");
    }

    // fermer l'api, cancellation token permet l'annulation de la tâche
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_webApp is not null)
        {
            // Arrête de recevoir des requêtes, puis libère les ressources.
            await _webApp.StopAsync(cancellationToken);
            await _webApp.DisposeAsync();
        }
        // base exécute aussi l'arrêt prévu par BackgroundService.
        await base.StopAsync(cancellationToken);
    }
}