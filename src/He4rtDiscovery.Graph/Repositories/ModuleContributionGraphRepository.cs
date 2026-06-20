using He4rtDiscovery.Domain.Entities;
using He4rtDiscovery.Graph.Client;
using Microsoft.Extensions.Logging;

namespace He4rtDiscovery.Graph.Repositories;

public sealed class ModuleContributionGraphRepository(
    Neo4jClient neo4j,
    ILogger<ModuleContributionGraphRepository> logger)
{
    private const string MergeQuery = """
        MATCH (p:Person { login: $login })
        MATCH (m:Module { id: $moduleId })
        MERGE (p)-[mod:MODIFIED]->(m)
        SET mod.changes      = $changes,
            mod.filesChanged = $filesChanged,
            mod.lastActivity = $lastActivity,
            mod.syncedAt     = $syncedAt
        """;

    public async Task SaveAsync(ModuleContribution contribution, CancellationToken cancellationToken = default)
    {
        logger.LogDebug(
            "Persistindo MODIFIED: {Login} → {Module} ({Changes} changes)",
            contribution.Contributor.Login,
            contribution.Module.Id,
            contribution.Changes);

        await neo4j.ExecuteAsync(MergeQuery, new
        {
            login = contribution.Contributor.Login,
            moduleId = contribution.Module.Id,
            changes = contribution.Changes,
            filesChanged = contribution.FilesChanged,
            lastActivity = contribution.LastActivity.ToUnixTimeSeconds(),
            syncedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        }, cancellationToken);
    }

    public async Task SaveManyAsync(
        IReadOnlyList<ModuleContribution> contributions,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Persistindo {Count} contribuições em módulos no Neo4j", contributions.Count);

        foreach (var contribution in contributions)
            await SaveAsync(contribution, cancellationToken);

        logger.LogInformation("Contribuições em módulos persistidas com sucesso");
    }
}