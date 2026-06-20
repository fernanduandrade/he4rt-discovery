using He4rtDiscovery.Domain.Entities;
using He4rtDiscovery.Domain.Options;
using He4rtDiscovery.Providers.Github.Client;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace He4rtDiscovery.Providers.Github.Collectors;

public sealed class ContributorCollector(
    GitHubClient client,
    GitHubSettings settings,
    ILogger<ContributorCollector> logger)
{
    private const int PageSize = 100;
    private const int GraphQlBatchSize = 50;

    private const string UserDetailsQuery = """
        query($logins: [String!]!) {
          nodes: search(query: $logins, type: USER, first: 50) {
            nodes {
              ... on User {
                login
                name
                email
                avatarUrl
                url
                company
                location
                bio
                isBot: isSiteAdmin
              }
            }
          }
        }
        """;

    private const string SingleUserQuery = """
        query($login: String!) {
          user(login: $login) {
            login
            name
            email
            avatarUrl
            url
            company
            location
            bio
          }
        }
        """;

    public async Task<IReadOnlyList<Contribution>> CollectAsync(
        IReadOnlyList<Repository> repositories,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Coletando contribuidores para {Count} repositórios", repositories.Count);

        var contributions = new List<Contribution>();
        var personCache = new Dictionary<string, Person>(StringComparer.OrdinalIgnoreCase);

        foreach (var repository in repositories)
        {
            if (repository.IsArchived)
            {
                logger.LogDebug("Pulando repositório arquivado: {Repo}", repository.Name);
                continue;
            }

            var repoContributions = await CollectForRepositoryAsync(repository, personCache, cancellationToken);
            contributions.AddRange(repoContributions);

            logger.LogDebug("Repositório {Repo}: {Count} contribuidores", repository.Name, repoContributions.Count);
        }

        logger.LogInformation(
            "Coleta de contribuidores concluída: {Contributions} contribuições, {People} pessoas únicas",
            contributions.Count,
            personCache.Count);

        return contributions.AsReadOnly();
    }

    private async Task<List<Contribution>> CollectForRepositoryAsync(
        Repository repository,
        Dictionary<string, Person> personCache,
        CancellationToken cancellationToken)
    {
        var rawContributors = await FetchContributorsFromRestAsync(repository, cancellationToken);
        var contributions = new List<Contribution>();

        foreach (var (login, commits) in rawContributors)
        {
            if (login.EndsWith("[bot]", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!personCache.TryGetValue(login, out var person))
            {
                person = await FetchPersonAsync(login, cancellationToken);
                personCache[login] = person;
            }

            contributions.Add(new Contribution
            {
                Contributor = person,
                Repository = repository,
                Commits = commits,
            });
        }

        return contributions;
    }

    private async Task<List<(string Login, int Commits)>> FetchContributorsFromRestAsync(
        Repository repository,
        CancellationToken cancellationToken)
    {
        var result = new List<(string, int)>();
        var page = 1;

        while (true)
        {
            var path = $"repos/{repository.FullName}/contributors?per_page={PageSize}&page={page}&anon=false";

            JsonElement[] items;
            try
            {
                var response = await client.GetRestAsync(path, cancellationToken);
                items = [.. response.EnumerateArray()];
            }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NoContent)
            {
                break;
            }

            if (items.Length == 0) break;

            foreach (var item in items)
            {
                var login = item.GetProperty("login").GetString()!;
                var commits = item.GetProperty("contributions").GetInt32();
                result.Add((login, commits));
            }

            if (items.Length < PageSize) break;
            page++;
        }

        return result;
    }

    private async Task<Person> FetchPersonAsync(string login, CancellationToken cancellationToken)
    {
        try
        {
            var data = await client.QueryAsync(SingleUserQuery, new { login }, cancellationToken);
            var user = data.GetProperty("user");

            return MapToPerson(user);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Não foi possível enriquecer dados do usuário {Login}. Usando dados mínimos.", login);

            return new Person
            {
                Login = login,
                ProfileUrl = $"https://github.com/{login}",
            };
        }
    }

    private static Person MapToPerson(JsonElement user)
    {
        static string? NullableString(JsonElement el, string prop) =>
            el.TryGetProperty(prop, out var v) && v.ValueKind != JsonValueKind.Null
                ? v.GetString()
                : null;

        return new Person
        {
            Login = user.GetProperty("login").GetString()!,
            Name = NullableString(user, "name"),
            Email = NullableString(user, "email"),
            AvatarUrl = NullableString(user, "avatarUrl"),
            ProfileUrl = user.GetProperty("url").GetString()!,
            Company = NullableString(user, "company"),
            Location = NullableString(user, "location"),
            Bio = NullableString(user, "bio"),
            IsBot = false,
        };
    }
}