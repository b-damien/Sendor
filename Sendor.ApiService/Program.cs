using Sendor.ApiService;

var builder = Host.CreateApplicationBuilder(args);

// Srvice de l'API
builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "SendorApiService";
});

// Tâche de fond 
builder.Services.AddHostedService<ApiHostWorker>();

// Construit l'hote et le démarre 
var host = builder.Build();
host.Run();