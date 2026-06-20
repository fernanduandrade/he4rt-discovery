using He4rtDiscovery.Artifacs;
using He4rtDiscovery.Artifacs.Exporters;
using He4rtDiscovery.Domain.Options;
using He4rtDiscovery.Graph.Client;
using He4rtDiscovery.Graph.Repositories;
using He4rtDiscovery.Providers.Github.Client;
using He4rtDiscovery.Providers.Github.Collectors;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace He4rtDiscovery.EntryPoint;

internal static class ServiceCollectionExtensions
{
    internal static IServiceCollection AddGitHub(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection(GitHubSettings.Section).Get<GitHubSettings>()
            ?? throw new InvalidOperationException("Configuração GitHub não encontrada.");

        services.AddSingleton(settings);
        services.AddHttpClient<GitHubClient>(client => GitHubClient.Configure(client, settings));

        services.AddSingleton<RepositoryCollector>();
        services.AddSingleton<ContributorCollector>();
        services.AddSingleton<ModuleCollector>();
        services.AddSingleton<TechnologyCollector>();
        services.AddSingleton<InteractionCollector>();

        return services;
    }

    internal static IServiceCollection AddGraph(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection(Neo4jSettings.Section).Get<Neo4jSettings>()
            ?? throw new InvalidOperationException("Configuração Neo4j não encontrada.");

        services.AddSingleton(settings);
        services.AddSingleton<Neo4jClient>();

        services.AddSingleton<RepositoryGraphRepository>();
        services.AddSingleton<PersonGraphRepository>();
        services.AddSingleton<ContributionGraphRepository>();
        services.AddSingleton<ModuleGraphRepository>();
        services.AddSingleton<ModuleContributionGraphRepository>();
        services.AddSingleton<TechnologyGraphRepository>();
        services.AddSingleton<InteractionGraphRepository>();

        return services;
    }

    internal static IServiceCollection AddArtifacts(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection(ArtifactSettings.Section).Get<ArtifactSettings>()
            ?? new ArtifactSettings();

        services.AddSingleton(settings);
        services.AddSingleton<CsvExporter>();
        services.AddSingleton<JsonExporter>();

        return services;
    }
}