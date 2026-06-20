using He4rtDiscovery.Domain.Entities;
using He4rtDiscovery.Graph.Client;
using Microsoft.Extensions.Logging;

namespace He4rtDiscovery.Graph.Repositories;

public sealed class TechnologyGraphRepository(Neo4jClient neo4j, ILogger<TechnologyGraphRepository> logger)
{
    private const string MergeTechnologyQuery = """
        MERGE (t:Technology { name: $name })
        SET t.category  = $category,
            t.syncedAt  = $syncedAt
        """;

    private const string MergeUsesQuery = """
        MATCH (r:Repository { fullName: $fullName })
        MATCH (t:Technology { name: $technologyName })
        MERGE (r)-[u:USES]->(t)
        SET u.isPrimary = $isPrimary,
            u.bytes     = $bytes,
            u.syncedAt  = $syncedAt
        """;

    public async Task SaveManyAsync(
        IReadOnlyList<TechnologyUsage> usages,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Persistindo {Count} usos de tecnologia no Neo4j", usages.Count);

        var uniqueTechnologies = usages
            .Select(u => u.Technology)
            .DistinctBy(t => t.Name)
            .ToList();

        foreach (var tech in uniqueTechnologies)
            await SaveTechnologyAsync(tech, cancellationToken);

        foreach (var usage in usages)
            await SaveUsageAsync(usage, cancellationToken);

        logger.LogInformation(
            "Tecnologias persistidas: {Techs} nós, {Usages} relacionamentos USES",
            uniqueTechnologies.Count,
            usages.Count);
    }

    private async Task SaveTechnologyAsync(Technology tech, CancellationToken cancellationToken)
    {
        logger.LogDebug("Persistindo tecnologia {Name} ({Category})", tech.Name, tech.Category);

        await neo4j.ExecuteAsync(MergeTechnologyQuery, new
        {
            name = tech.Name,
            category = tech.Category.ToString(),
            syncedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        }, cancellationToken);
    }

    private async Task SaveUsageAsync(TechnologyUsage usage, CancellationToken cancellationToken)
    {
        logger.LogDebug(
            "Persistindo USES: {Repo} → {Tech} (isPrimary: {IsPrimary})",
            usage.Repository.FullName,
            usage.Technology.Name,
            usage.IsPrimary);

        await neo4j.ExecuteAsync(MergeUsesQuery, new
        {
            fullName = usage.Repository.FullName,
            technologyName = usage.Technology.Name,
            isPrimary = usage.IsPrimary,
            bytes = usage.Bytes,
            syncedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        }, cancellationToken);
    }
}