using Sendor.ApiService;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "SendorApiService";
});
builder.Services.AddHostedService<ApiHostWorker>();

var host = builder.Build();
host.Run();