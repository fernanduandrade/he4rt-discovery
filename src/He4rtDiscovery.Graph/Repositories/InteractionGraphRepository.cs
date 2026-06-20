using He4rtDiscovery.Domain.Entities;
using He4rtDiscovery.Graph.Client;
using Microsoft.Extensions.Logging;

namespace He4rtDiscovery.Graph.Repositories;

public sealed class InteractionGraphRepository(
    Neo4jClient neo4j,
    ILogger<InteractionGraphRepository> logger)
{
    private const string MergeQuery = """
        MATCH (a:Person { login: $loginA })
        MATCH (b:Person { login: $loginB })
        MERGE (a)-[i:INTERACTED_WITH]->(b)
        SET i.weight       = $weight,
            i.reviews      = $reviews,
            i.comments     = $comments,
            i.lastActivity = $lastActivity,
            i.syncedAt     = $syncedAt
        """;

    public async Task SaveAsync(Interaction interaction, CancellationToken cancellationToken = default)
    {
        logger.LogDebug(
            "Persistindo INTERACTED_WITH: {A} ↔ {B} (weight: {Weight})",
            interaction.LoginA,
            interaction.LoginB,
            interaction.Weight);

        await neo4j.ExecuteAsync(MergeQuery, new
        {
            loginA = interaction.LoginA,
            loginB = interaction.LoginB,
            weight = interaction.Weight,
            reviews = interaction.Reviews,
            comments = interaction.Comments,
            lastActivity = interaction.LastActivity.ToUnixTimeSeconds(),
            syncedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        }, cancellationToken);
    }

    public async Task SaveManyAsync(
        IReadOnlyList<Interaction> interactions,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Persistindo {Count} interações entre pessoas no Neo4j", interactions.Count);

        foreach (var interaction in interactions)
            await SaveAsync(interaction, cancellationToken);

        logger.LogInformation("Interações persistidas com sucesso");
    }
}