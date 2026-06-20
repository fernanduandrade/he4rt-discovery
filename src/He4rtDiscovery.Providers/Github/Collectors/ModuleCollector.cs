using He4rtDiscovery.Domain.Entities;
using He4rtDiscovery.Domain.Options;
using He4rtDiscovery.Providers.Github.Client;
using Microsoft.Extensions.Logging;

namespace He4rtDiscovery.Providers.Github.Collectors;

public sealed class ModuleCollector(
    GitHubClient client,
    GitHubSettings settings,
    ILogger<ModuleCollector> logger)
{
    private const int MaxCommitsPerRepo = 500;
    private const int CommitsPerPage = 50;

    private const string CommitsQuery = """
        query($owner: String!, $repo: String!, $after: String) {
          repository(owner: $owner, name: $repo) {
            defaultBranchRef {
              target {
                ... on Commit {
                  history(first: 50, after: $after) {
                    pageInfo {
                      hasNextPage
                      endCursor
                    }
                    nodes {
                      oid
                      committedDate
                      author {
                        user { login }
                        email
                        name
                      }
                    }
                  }
                }
              }
            }
          }
        }
        """;

    public async Task<(IReadOnlyList<Domain.Entities.Module> Modules, IReadOnlyList<ModuleContribution> Contributions)> CollectAsync(
        IReadOnlyList<Repository> repositories,
        IReadOnlyList<Person> knownPeople,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Analisando histórico de commits para {Count} repositórios", repositories.Count);

        var peopleByLogin = knownPeople.ToDictionary(p => p.Login, StringComparer.OrdinalIgnoreCase);
        var allModules = new Dictionary<string, Domain.Entities.Module>();
        var aggregated = new Dictionary<(string Login, string ModuleId), ModuleAggregation>();

        foreach (var repo in repositories)
        {
            if (repo.IsArchived)
            {
                logger.LogDebug("Pulando repositório arquivado: {Repo}", repo.Name);
                continue;
            }

            await ProcessRepositoryAsync(repo, peopleByLogin, allModules, aggregated, cancellationToken);
        }

        var contributions = BuildContributions(aggregated, allModules, peopleByLogin);

        logger.LogInformation(
            "Análise concluída: {Modules} módulos, {Contributions} contribuições em módulos",
            allModules.Count,
            contributions.Count);

        return (allModules.Values.ToList().AsReadOnly(), contributions);
    }

    private async Task ProcessRepositoryAsync(
        Repository repo,
        Dictionary<string, Person> peopleByLogin,
        Dictionary<string, Domain.Entities.Module> allModules,
        Dictionary<(string, string), ModuleAggregation> aggregated,
        CancellationToken cancellationToken)
    {
        logger.LogDebug("Analisando repositório: {Repo}", repo.Name);

        var (owner, repoName) = SplitFullName(repo.FullName);
        var commitsProcessed = 0;
        string? cursor = null;

        do
        {
            var variables = new { owner, repo = repoName, after = cursor };
            CommitPage? page;

            try
            {
                page = await FetchCommitPageAsync(variables, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Erro ao buscar commits de {Repo}. Pulando.", repo.Name);
                break;
            }

            if (page is null) break;

            foreach (var commit in page.Commits)
            {
                var login = commit.Login;
                if (login is null || !peopleByLogin.ContainsKey(login))
                    continue;

                var files = await FetchCommitFilesAsync(repo.FullName, commit.Oid, cancellationToken);

                foreach (var filePath in files)
                {
                    var modulePath = ExtractModulePath(filePath);
                    if (modulePath is null) continue;

                    var moduleId = $"{repo.FullName}/{modulePath}";

                    if (!allModules.ContainsKey(moduleId))
                    {
                        allModules[moduleId] = new Domain.Entities.Module
                        {
                            Id = moduleId,
                            Name = modulePath.Split('/').Last(),
                            Path = modulePath,
                            RepositoryFullName = repo.FullName,
                        };
                    }

                    var key = (login, moduleId);
                    if (!aggregated.TryGetValue(key, out var agg))
                    {
                        agg = new ModuleAggregation { Login = login, ModuleId = moduleId };
                        aggregated[key] = agg;
                    }

                    agg.Changes++;
                    agg.Files.Add(filePath);
                    if (commit.CommittedDate > agg.LastActivity)
                        agg.LastActivity = commit.CommittedDate;
                }

                commitsProcessed++;
            }

            cursor = page.HasNextPage ? page.EndCursor : null;
        }
        while (cursor is not null && commitsProcessed < MaxCommitsPerRepo);

        logger.LogDebug("Repositório {Repo}: {Commits} commits analisados", repo.Name, commitsProcessed);
    }

    private async Task<CommitPage?> FetchCommitPageAsync(object variables, CancellationToken cancellationToken)
    {
        var data = await client.QueryAsync(CommitsQuery, variables, cancellationToken);

        var defaultBranch = data.GetProperty("repository").GetProperty("defaultBranchRef");
        if (defaultBranch.ValueKind == System.Text.Json.JsonValueKind.Null)
            return null;

        var history = defaultBranch.GetProperty("target").GetProperty("history");
        var pageInfo = history.GetProperty("pageInfo");

        var commits = history.GetProperty("nodes").EnumerateArray().Select(node =>
        {
            var author = node.GetProperty("author");
            string? login = null;

            if (author.TryGetProperty("user", out var user) &&
                user.ValueKind != System.Text.Json.JsonValueKind.Null)
            {
                login = user.GetProperty("login").GetString();
            }

            return new CommitInfo(
                Oid: node.GetProperty("oid").GetString()!,
                CommittedDate: node.GetProperty("committedDate").GetDateTimeOffset(),
                Login: login
            );
        }).ToList();

        return new CommitPage(
            Commits: commits,
            HasNextPage: pageInfo.GetProperty("hasNextPage").GetBoolean(),
            EndCursor: pageInfo.GetProperty("endCursor").GetString()
        );
    }

    private async Task<List<string>> FetchCommitFilesAsync(
        string repoFullName,
        string sha,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await client.GetRestAsync(
                $"repos/{repoFullName}/commits/{sha}",
                cancellationToken);

            if (!response.TryGetProperty("files", out var filesEl))
                return [];

            return filesEl
                .EnumerateArray()
                .Select(f => f.GetProperty("filename").GetString()!)
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToList();
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Não foi possível obter arquivos do commit {Sha}", sha);
            return [];
        }
    }

    private static IReadOnlyList<ModuleContribution> BuildContributions(
        Dictionary<(string Login, string ModuleId), ModuleAggregation> aggregated,
        Dictionary<string, Domain.Entities.Module> allModules,
        Dictionary<string, Person> peopleByLogin)
    {
        var result = new List<ModuleContribution>();

        foreach (var agg in aggregated.Values)
        {
            if (!allModules.TryGetValue(agg.ModuleId, out var module)) continue;
            if (!peopleByLogin.TryGetValue(agg.Login, out var person)) continue;

            result.Add(new ModuleContribution
            {
                Contributor = person,
                Module = module,
                Changes = agg.Changes,
                FilesChanged = agg.Files.Count,
                LastActivity = agg.LastActivity,
            });
        }

        return result.AsReadOnly();
    }

    private static string? ExtractModulePath(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return null;

        var parts = filePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return null;

        var root = parts[0];
        if (root.StartsWith('.')) return null;

        return root;
    }

    private static (string Owner, string Repo) SplitFullName(string fullName)
    {
        var parts = fullName.Split('/');
        return (parts[0], parts[1]);
    }

    private sealed class ModuleAggregation
    {
        public string Login { get; init; } = string.Empty;
        public string ModuleId { get; init; } = string.Empty;
        public int Changes { get; set; }
        public HashSet<string> Files { get; } = [];
        public DateTimeOffset LastActivity { get; set; }
    }

    private sealed record CommitInfo(
        string Oid,
        DateTimeOffset CommittedDate,
        string? Login);

    private sealed record CommitPage(
        List<CommitInfo> Commits,
        bool HasNextPage,
        string? EndCursor);
}