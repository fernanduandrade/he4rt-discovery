using He4rtDiscovery.Domain.Options;
using Microsoft.Extensions.Logging;
using Neo4j.Driver;

namespace He4rtDiscovery.Graph.Client;

public sealed class Neo4jClient(Neo4jSettings settings, ILogger<Neo4jClient> logger) : IAsyncDisposable
{
    private readonly IDriver _driver = GraphDatabase.Driver(
        settings.Uri,
        AuthTokens.Basic(settings.User, settings.Password)
    );

    public async Task ExecuteAsync(string cypher, object? parameters = null, CancellationToken cancellationToken = default)
    {
        await using var session = _driver.AsyncSession();

        await session.ExecuteWriteAsync(async tx =>
        {
            await tx.RunAsync(cypher, parameters);
        });
    }

    public async Task<IReadOnlyList<IRecord>> QueryAsync(string cypher, object? parameters = null, CancellationToken cancellationToken = default)
    {
        await using var session = _driver.AsyncSession();

        return await session.ExecuteReadAsync(async tx =>
        {
            var cursor = await tx.RunAsync(cypher, parameters);
            return await cursor.ToListAsync();
        });
    }

    public async Task VerifyConnectivityAsync(CancellationToken cancellationToken = default)
    {
        await _driver.VerifyConnectivityAsync();
        logger.LogInformation("Conectado ao Neo4j com sucesso");
    }

    public async ValueTask DisposeAsync() => await _driver.DisposeAsync();
}