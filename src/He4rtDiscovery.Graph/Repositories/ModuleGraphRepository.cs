using He4rtDiscovery.Domain.Entities;
using He4rtDiscovery.Graph.Client;
using Microsoft.Extensions.Logging;

namespace He4rtDiscovery.Graph.Repositories;

public sealed class ModuleGraphRepository(Neo4jClient neo4j, ILogger<ModuleGraphRepository> logger)
{
    private const string MergeModuleQuery = """
        MERGE (m:Module { id: $id })
        SET m.name               = $name,
            m.path               = $path,
            m.repositoryFullName = $repositoryFullName,
            m.syncedAt           = $syncedAt
        WITH m
        MATCH (r:Repository { fullName: $repositoryFullName })
        MERGE (m)-[:PART_OF]->(r)
        """;

    public async Task SaveAsync(Module module, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Persistindo módulo {Id}", module.Id);

        await neo4j.ExecuteAsync(MergeModuleQuery, new
        {
            id = module.Id,
            name = module.Name,
            path = module.Path,
            repositoryFullName = module.RepositoryFullName,
            syncedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        }, cancellationToken);
    }

    public async Task SaveManyAsync(IReadOnlyList<Module> modules, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Persistindo {Count} módulos no Neo4j", modules.Count);

        foreach (var module in modules)
            await SaveAsync(module, cancellationToken);

        logger.LogInformation("Módulos persistidos com sucesso");
    }
}