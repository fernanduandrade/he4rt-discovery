using He4rtDiscovery.Domain.Entities;
using He4rtDiscovery.Domain.Options;
using He4rtDiscovery.Providers.Github.Client;
using Microsoft.Extensions.Logging;

namespace He4rtDiscovery.Providers.Github.Collectors;

public sealed class InteractionCollector(
    GitHubClient client,
    GitHubSettings settings,
    ILogger<InteractionCollector> logger)
{
    private const int ItemsPerPage = 50;
    private const int MaxPrsPerRepo = 200;
    private const int MaxIssuesPerRepo = 100;

    private const string PullRequestsQuery = """
        query($owner: String!, $repo: String!, $after: String) {
          repository(owner: $owner, name: $repo) {
            pullRequests(first: 50, after: $after, states: [MERGED, CLOSED, OPEN], orderBy: { field: UPDATED_AT, direction: DESC }) {
              pageInfo { hasNextPage endCursor }
              nodes {
                author { login }
                updatedAt
                reviews(first: 20) {
                  nodes {
                    author { login }
                    submittedAt
                  }
                }
                comments(first: 20) {
                  nodes {
                    author { login }
                    createdAt
                  }
                }
              }
            }
          }
        }
        """;

    private const string IssuesQuery = """
        query($owner: String!, $repo: String!, $after: String) {
          repository(owner: $owner, name: $repo) {
            issues(first: 50, after: $after, orderBy: { field: UPDATED_AT, direction: DESC }) {
              pageInfo { hasNextPage endCursor }
              nodes {
                author { login }
                updatedAt
                comments(first: 20) {
                  nodes {
                    author { login }
                    createdAt
                  }
                }
              }
            }
          }
        }
        """;

    public async Task<IReadOnlyList<Interaction>> CollectAsync(
        IReadOnlyList<Repository> repositories,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Descobrindo interações em {Count} repositórios", repositories.Count);

        var aggregated = new Dictionary<(string, string), InteractionAggregation>();

        foreach (var repo in repositories)
        {
            if (repo.IsArchived) continue;

            var (owner, repoName) = SplitFullName(repo.FullName);

            await ProcessPullRequestsAsync(owner, repoName, aggregated, cancellationToken);
            await ProcessIssuesAsync(owner, repoName, aggregated, cancellationToken);
        }

        var interactions = aggregated.Values
            .Where(a => a.Weight > 0)
            .Select(a => Interaction.Create(
                a.LoginA,
                a.LoginB,
                a.Reviews,
                a.Comments,
                a.LastActivity))
            .ToList()
            .AsReadOnly();

        logger.LogInformation(
            "Interações descobertas: {Count} pares de colaboração únicos",
            interactions.Count);

        return interactions;
    }

    private async Task ProcessPullRequestsAsync(
        string owner,
        string repo,
        Dictionary<(string, string), InteractionAggregation> aggregated,
        CancellationToken cancellationToken)
    {
        string? cursor = null;
        var processed = 0;

        do
        {
            var variables = new { owner, repo, after = cursor };
            System.Text.Json.JsonElement data;

            try
            {
                data = await client.QueryAsync(PullRequestsQuery, variables, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Erro ao buscar PRs de {Owner}/{Repo}", owner, repo);
                return;
            }

            var prs = data
                .GetProperty("repository")
                .GetProperty("pullRequests");

            var pageInfo = prs.GetProperty("pageInfo");
            cursor = pageInfo.GetProperty("hasNextPage").GetBoolean()
                ? pageInfo.GetProperty("endCursor").GetString()
                : null;

            foreach (var pr in prs.GetProperty("nodes").EnumerateArray())
            {
                var prAuthor = GetLogin(pr, "author");
                var updatedAt = pr.GetProperty("updatedAt").GetDateTimeOffset();

                foreach (var review in pr.GetProperty("reviews").GetProperty("nodes").EnumerateArray())
                {
                    var reviewer = GetLogin(review, "author");
                    if (reviewer is null || prAuthor is null || reviewer == prAuthor) continue;

                    var submittedAt = review.TryGetProperty("submittedAt", out var sat) &&
                                      sat.ValueKind != System.Text.Json.JsonValueKind.Null
                        ? sat.GetDateTimeOffset()
                        : updatedAt;

                    AddReview(aggregated, prAuthor, reviewer, submittedAt);
                }

                foreach (var comment in pr.GetProperty("comments").GetProperty("nodes").EnumerateArray())
                {
                    var commenter = GetLogin(comment, "author");
                    if (commenter is null || prAuthor is null || commenter == prAuthor) continue;

                    var createdAt = comment.GetProperty("createdAt").GetDateTimeOffset();
                    AddComment(aggregated, prAuthor, commenter, createdAt);
                }

                processed++;
            }
        }
        while (cursor is not null && processed < MaxPrsPerRepo);

        logger.LogDebug("PRs processados em {Owner}/{Repo}: {Count}", owner, repo, processed);
    }

    private async Task ProcessIssuesAsync(
        string owner,
        string repo,
        Dictionary<(string, string), InteractionAggregation> aggregated,
        CancellationToken cancellationToken)
    {
        string? cursor = null;
        var processed = 0;

        do
        {
            var variables = new { owner, repo, after = cursor };
            System.Text.Json.JsonElement data;

            try
            {
                data = await client.QueryAsync(IssuesQuery, variables, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Erro ao buscar Issues de {Owner}/{Repo}", owner, repo);
                return;
            }

            var issues = data
                .GetProperty("repository")
                .GetProperty("issues");

            var pageInfo = issues.GetProperty("pageInfo");
            cursor = pageInfo.GetProperty("hasNextPage").GetBoolean()
                ? pageInfo.GetProperty("endCursor").GetString()
                : null;

            foreach (var issue in issues.GetProperty("nodes").EnumerateArray())
            {
                var issueAuthor = GetLogin(issue, "author");
                var commentNodes = issue.GetProperty("comments").GetProperty("nodes")
                    .EnumerateArray()
                    .ToList();

                foreach (var comment in commentNodes)
                {
                    var commenter = GetLogin(comment, "author");
                    if (commenter is null || issueAuthor is null || commenter == issueAuthor) continue;

                    var createdAt = comment.GetProperty("createdAt").GetDateTimeOffset();
                    AddComment(aggregated, issueAuthor, commenter, createdAt);
                }

                processed++;
            }
        }
        while (cursor is not null && processed < MaxIssuesPerRepo);

        logger.LogDebug("Issues processadas em {Owner}/{Repo}: {Count}", owner, repo, processed);
    }

    private static void AddReview(
        Dictionary<(string, string), InteractionAggregation> aggregated,
        string loginX,
        string loginY,
        DateTimeOffset at)
    {
        var key = NormalizedKey(loginX, loginY);
        var agg = GetOrCreate(aggregated, key);
        agg.Reviews++;
        if (at > agg.LastActivity) agg.LastActivity = at;
    }

    private static void AddComment(
        Dictionary<(string, string), InteractionAggregation> aggregated,
        string loginX,
        string loginY,
        DateTimeOffset at)
    {
        var key = NormalizedKey(loginX, loginY);
        var agg = GetOrCreate(aggregated, key);
        agg.Comments++;
        if (at > agg.LastActivity) agg.LastActivity = at;
    }

    private static InteractionAggregation GetOrCreate(
        Dictionary<(string, string), InteractionAggregation> dict,
        (string A, string B) key)
    {
        if (!dict.TryGetValue(key, out var agg))
        {
            agg = new InteractionAggregation { LoginA = key.A, LoginB = key.B };
            dict[key] = agg;
        }

        return agg;
    }

    private static (string A, string B) NormalizedKey(string x, string y) =>
        string.Compare(x, y, StringComparison.OrdinalIgnoreCase) <= 0 ? (x, y) : (y, x);

    private static string? GetLogin(System.Text.Json.JsonElement node, string prop)
    {
        if (!node.TryGetProperty(prop, out var authorEl)) return null;
        if (authorEl.ValueKind == System.Text.Json.JsonValueKind.Null) return null;
        if (!authorEl.TryGetProperty("login", out var loginEl)) return null;

        var login = loginEl.GetString();

        return login is null || login.EndsWith("[bot]", StringComparison.OrdinalIgnoreCase)
            ? null
            : login;
    }

    private static (string Owner, string Repo) SplitFullName(string fullName)
    {
        var parts = fullName.Split('/');
        return (parts[0], parts[1]);
    }

    private sealed class InteractionAggregation
    {
        public string LoginA { get; init; } = string.Empty;
        public string LoginB { get; init; } = string.Empty;
        public int Reviews { get; set; }
        public int Comments { get; set; }
        public int Weight => Reviews + Comments;
        public DateTimeOffset LastActivity { get; set; }
    }
}