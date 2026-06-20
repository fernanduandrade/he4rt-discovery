using He4rtDiscovery.Domain.Entities;
using He4rtDiscovery.Domain.Options;
using He4rtDiscovery.Providers.Github.Client;
using Microsoft.Extensions.Logging;

namespace He4rtDiscovery.Providers.Github.Collectors;

public sealed class RepositoryCollector(GitHubClient client, GitHubSettings settings, ILogger<RepositoryCollector> logger)
{
    private const int PageSize = 50;

    private const string Query = """
        query($org: String!, $first: Int!, $after: String) {
          organization(login: $org) {
            repositories(first: $first, after: $after, isFork: false, orderBy: { field: UPDATED_AT, direction: DESC }) {
              pageInfo {
                hasNextPage
                endCursor
              }
              nodes {
                name
                nameWithOwner
                description
                url
                primaryLanguage { name }
                isArchived
                isFork
                stargazerCount
                forkCount
                createdAt
                updatedAt
                pushedAt
              }
            }
          }
        }
        """;

    public async Task<IReadOnlyList<Repository>> CollectAsync(CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Coletando repositórios da organização {Org}", settings.Organization);

        var repositories = new List<Repository>();
        string? cursor = null;
        var page = 1;

        do
        {
            logger.LogDebug("Coletando página {Page} de repositórios (cursor: {Cursor})", page, cursor ?? "início");

            var variables = new { org = settings.Organization, first = PageSize, after = cursor };
            var data = await client.QueryAsync(Query, variables, cancellationToken);

            var reposData = data
                .GetProperty("organization")
                .GetProperty("repositories");

            var pageInfo = reposData.GetProperty("pageInfo");
            var hasNextPage = pageInfo.GetProperty("hasNextPage").GetBoolean();
            cursor = hasNextPage ? pageInfo.GetProperty("endCursor").GetString() : null;

            foreach (var node in reposData.GetProperty("nodes").EnumerateArray())
            {
                var repo = MapToRepository(node);
                repositories.Add(repo);
            }

            logger.LogDebug("Página {Page}: {Count} repositórios coletados até agora", page, repositories.Count);
            page++;
        }
        while (cursor is not null);

        logger.LogInformation("Coleta concluída: {Total} repositórios encontrados", repositories.Count);

        return repositories.AsReadOnly();
    }

    private static Repository MapToRepository(System.Text.Json.JsonElement node)
    {
        var primaryLanguage = node.TryGetProperty("primaryLanguage", out var lang) && lang.ValueKind != System.Text.Json.JsonValueKind.Null
            ? lang.GetProperty("name").GetString()
            : null;

        return new Repository
        {
            Name = node.GetProperty("name").GetString()!,
            FullName = node.GetProperty("nameWithOwner").GetString()!,
            Description = node.TryGetProperty("description", out var desc) && desc.ValueKind != System.Text.Json.JsonValueKind.Null ? desc.GetString() : null,
            Url = node.GetProperty("url").GetString()!,
            PrimaryLanguage = primaryLanguage,
            IsArchived = node.GetProperty("isArchived").GetBoolean(),
            IsFork = node.GetProperty("isFork").GetBoolean(),
            StarCount = node.GetProperty("stargazerCount").GetInt32(),
            ForkCount = node.GetProperty("forkCount").GetInt32(),
            CreatedAt = node.GetProperty("createdAt").GetDateTimeOffset(),
            UpdatedAt = node.GetProperty("updatedAt").GetDateTimeOffset(),
            PushedAt = node.TryGetProperty("pushedAt", out var pushed) && pushed.ValueKind != System.Text.Json.JsonValueKind.Null
                            ? pushed.GetDateTimeOffset()
                            : null,
        };
    }
}