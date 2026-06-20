using He4rtDiscovery.EntryPoint;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var host = Host.CreateApplicationBuilder(args);

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
    .AddEnvironmentVariables()
    .Build();

host.Services
    .AddGitHub(configuration)
    .AddGraph(configuration)
    .AddArtifacts(configuration)
    .AddSingleton<DiscoveryPipeline>();

var app = host.Build();


var pipeline = app.Services.GetRequiredService<DiscoveryPipeline>();
var logger = app.Services.GetRequiredService<ILogger<Program>>();

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
    logger.LogWarning("Cancelamento solicitado pelo usuário.");
};

try
{
    await pipeline.RunAsync(cts.Token);
}
catch (OperationCanceledException)
{
    logger.LogWarning("Pipeline cancelado.");
}
catch (Exception ex)
{
    logger.LogCritical(ex, "Erro fatal no pipeline.");
    return 1;
}

return 0;