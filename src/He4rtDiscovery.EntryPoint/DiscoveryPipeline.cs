using He4rtDiscovery.Artifacs.Exporters;
using He4rtDiscovery.Graph.Client;
using He4rtDiscovery.Graph.Repositories;
using He4rtDiscovery.Providers.Github.Collectors;
using Microsoft.Extensions.Logging;

namespace He4rtDiscovery.EntryPoint;

internal sealed class DiscoveryPipeline(
    Neo4jClient neo4j,
    RepositoryCollector repositoryCollector,
    ContributorCollector contributorCollector,
    ModuleCollector moduleCollector,
    TechnologyCollector technologyCollector,
    InteractionCollector interactionCollector,
    RepositoryGraphRepository repositoryGraphRepo,
    PersonGraphRepository personGraphRepo,
    ContributionGraphRepository contributionGraphRepo,
    ModuleGraphRepository moduleGraphRepo,
    ModuleContributionGraphRepository moduleContributionGraphRepo,
    TechnologyGraphRepository technologyGraphRepo,
    InteractionGraphRepository interactionGraphRepo,
    CsvExporter csvExporter,
    JsonExporter jsonExporter,
    ILogger<DiscoveryPipeline> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        logger.LogInformation("=== Pipeline iniciado ===");

        await neo4j.VerifyConnectivityAsync(cancellationToken);

        logger.LogInformation("--- [Sprint 1] Descobrindo repositórios ---");
        var repositories = await repositoryCollector.CollectAsync(cancellationToken);
        await repositoryGraphRepo.SaveManyAsync(repositories, cancellationToken);

        logger.LogInformation("--- [Sprint 2] Descobrindo contribuidores ---");
        var contributions = await contributorCollector.CollectAsync(repositories, cancellationToken);

        var uniquePeople = contributions
            .Select(c => c.Contributor)
            .DistinctBy(p => p.Login)
            .ToList();

        await personGraphRepo.SaveManyAsync(uniquePeople, cancellationToken);
        await contributionGraphRepo.SaveManyAsync(contributions, cancellationToken);

        logger.LogInformation("--- [Sprint 3] Analisando módulos via histórico de commits ---");
        var (modules, moduleContributions) = await moduleCollector.CollectAsync(repositories, uniquePeople, cancellationToken);

        await moduleGraphRepo.SaveManyAsync(modules, cancellationToken);
        await moduleContributionGraphRepo.SaveManyAsync(moduleContributions, cancellationToken);

        logger.LogInformation("--- [Sprint 4] Identificando tecnologias ---");
        var technologyUsages = await technologyCollector.CollectAsync(repositories, cancellationToken);
        await technologyGraphRepo.SaveManyAsync(technologyUsages, cancellationToken);

        logger.LogInformation("--- [Sprint 5] Descobrindo interações entre pessoas ---");
        var interactions = await interactionCollector.CollectAsync(repositories, cancellationToken);
        await interactionGraphRepo.SaveManyAsync(interactions, cancellationToken);

        logger.LogInformation(
            "=== Pipeline concluído ===\n" +
            "  Repositórios:              {Repos}\n" +
            "  Pessoas:                   {People}\n" +
            "  Contribuições (repo):      {Contribs}\n" +
            "  Módulos:                   {Modules}\n" +
            "  Contribuições (módulo):    {ModContribs}\n" +
            "  Usos de tecnologia:        {Techs}\n" +
            "  Interações entre pessoas:  {Interactions}",
            repositories.Count,
            uniquePeople.Count,
            contributions.Count,
            modules.Count,
            moduleContributions.Count,
            technologyUsages.Count,
            interactions.Count);

        logger.LogInformation("Iniciando exportação dos artefatos finais...");
        await Task.WhenAll(
            csvExporter.ExportAsync(cancellationToken),
            jsonExporter.ExportAsync(cancellationToken));

        logger.LogInformation("Exportação dos artefatos finais concluída.");
    }
}