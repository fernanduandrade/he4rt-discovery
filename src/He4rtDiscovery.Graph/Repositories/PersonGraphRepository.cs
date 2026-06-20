using He4rtDiscovery.Domain.Entities;
using He4rtDiscovery.Graph.Client;
using Microsoft.Extensions.Logging;

namespace He4rtDiscovery.Graph.Repositories;

public sealed class PersonGraphRepository(Neo4jClient neo4j, ILogger<PersonGraphRepository> logger)
{
    private const string MergeQuery = """
        MERGE (p:Person { login: $login })
        SET p.name       = $name,
            p.email      = $email,
            p.avatarUrl  = $avatarUrl,
            p.profileUrl = $profileUrl,
            p.company    = $company,
            p.location   = $location,
            p.bio        = $bio,
            p.isBot      = $isBot,
            p.syncedAt   = $syncedAt
        """;

    public async Task SaveAsync(Person person, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Persistindo pessoa {Login}", person.Login);

        await neo4j.ExecuteAsync(MergeQuery, new
        {
            login = person.Login,
            name = person.Name,
            email = person.Email,
            avatarUrl = person.AvatarUrl,
            profileUrl = person.ProfileUrl,
            company = person.Company,
            location = person.Location,
            bio = person.Bio,
            isBot = person.IsBot,
            syncedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        }, cancellationToken);
    }

    public async Task SaveManyAsync(IEnumerable<Person> people, CancellationToken cancellationToken = default)
    {
        var list = people.ToList();
        logger.LogInformation("Persistindo {Count} pessoas no Neo4j", list.Count);

        foreach (var person in list)
            await SaveAsync(person, cancellationToken);

        logger.LogInformation("Pessoas persistidas com sucesso");
    }
}