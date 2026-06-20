using He4rtDiscovery.Domain.Entities;
using He4rtDiscovery.Graph.Client;
using Microsoft.Extensions.Logging;

namespace He4rtDiscovery.Graph.Repositories;

public sealed class ContributionGraphRepository(Neo4jClient neo4j, ILogger<ContributionGraphRepository> logger)
{
    private const string MergeQuery = """
        MATCH (p:Person { login: $login })
        MATCH (r:Repository { fullName: $fullName })
        MERGE (p)-[c:CONTRIBUTED_TO]->(r)
        SET c.commits   = $commits,
            c.syncedAt  = $syncedAt
        """;

    public async Task SaveAsync(Contribution contribution, CancellationToken cancellationToken = default)
    {
        logger.LogDebug(
            "Persistindo contribuição: {Login} → {Repo} ({Commits} commits)",
            contribution.Contributor.Login,
            contribution.Repository.FullName,
            contribution.Commits);

        await neo4j.ExecuteAsync(MergeQuery, new
        {
            login = contribution.Contributor.Login,
            fullName = contribution.Repository.FullName,
            commits = contribution.Commits,
            syncedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        }, cancellationToken);
    }

    public async Task SaveManyAsync(IReadOnlyList<Contribution> contributions, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Persistindo {Count} contribuições no Neo4j", contributions.Count);

        foreach (var contribution in contributions)
            await SaveAsync(contribution, cancellationToken);

        logger.LogInformation("Contribuições persistidas com sucesso");
    }
}