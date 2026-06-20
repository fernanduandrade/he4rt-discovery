using He4rtDiscovery.Domain.Entities;
using He4rtDiscovery.Graph.Client;
using Microsoft.Extensions.Logging;

namespace He4rtDiscovery.Graph.Repositories;

public sealed class RepositoryGraphRepository(Neo4jClient neo4j, ILogger<RepositoryGraphRepository> logger)
{
    private const string MergeQuery = """
        MERGE (r:Repository { fullName: $fullName })
        SET r.name           = $name,
            r.description    = $description,
            r.url            = $url,
            r.primaryLanguage = $primaryLanguage,
            r.isArchived     = $isArchived,
            r.isFork         = $isFork,
            r.starCount      = $starCount,
            r.forkCount      = $forkCount,
            r.createdAt      = $createdAt,
            r.updatedAt      = $updatedAt,
            r.pushedAt       = $pushedAt,
            r.syncedAt       = $syncedAt
        """;

    public async Task SaveManyAsync(IReadOnlyList<Repository> repositories, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Persistindo {Count} repositórios no Neo4j", repositories.Count);

        foreach (var repo in repositories)
        {
            await SaveAsync(repo, cancellationToken);
        }

        logger.LogInformation("Repositórios persistidos com sucesso");
    }

    public async Task SaveAsync(Repository repo, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Persistindo repositório {FullName}", repo.FullName);

        await neo4j.ExecuteAsync(MergeQuery, new
        {
            fullName = repo.FullName,
            name = repo.Name,
            description = repo.Description,
            url = repo.Url,
            primaryLanguage = repo.PrimaryLanguage,
            isArchived = repo.IsArchived,
            isFork = repo.IsFork,
            starCount = repo.StarCount,
            forkCount = repo.ForkCount,
            createdAt = repo.CreatedAt.ToUnixTimeSeconds(),
            updatedAt = repo.UpdatedAt.ToUnixTimeSeconds(),
            pushedAt = repo.PushedAt?.ToUnixTimeSeconds(),
            syncedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        }, cancellationToken);
    }
}