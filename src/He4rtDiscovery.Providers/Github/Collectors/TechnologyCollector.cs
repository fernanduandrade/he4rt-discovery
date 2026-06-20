using He4rtDiscovery.Domain.Entities;
using He4rtDiscovery.Providers.Github.Client;
using Microsoft.Extensions.Logging;

namespace He4rtDiscovery.Providers.Github.Collectors;

public sealed class TechnologyCollector(
    GitHubClient client,
    ILogger<TechnologyCollector> logger)
{
    public async Task<IReadOnlyList<TechnologyUsage>> CollectAsync(
        IReadOnlyList<Repository> repositories,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Identificando tecnologias em {Count} repositórios", repositories.Count);

        var usages = new List<TechnologyUsage>();

        foreach (var repo in repositories)
        {
            if (repo.IsArchived) continue;

            var repoUsages = await CollectForRepositoryAsync(repo, cancellationToken);
            usages.AddRange(repoUsages);
        }

        var uniqueTechs = usages.Select(u => u.Technology.Name).Distinct().Count();
        logger.LogInformation(
            "Tecnologias identificadas: {Usages} usos, {Unique} tecnologias únicas",
            usages.Count, uniqueTechs);

        return usages.AsReadOnly();
    }

    private async Task<List<TechnologyUsage>> CollectForRepositoryAsync(
        Repository repo,
        CancellationToken cancellationToken)
    {
        var usages = new List<TechnologyUsage>();

        foreach (var lang in repo.Languages)
        {
            usages.Add(new TechnologyUsage
            {
                Repository = repo,
                Technology = new Technology
                {
                    Name = lang.Name,
                    Category = TechnologyCategory.Language,
                },
                IsPrimary = lang.Name == repo.PrimaryLanguage,
                Bytes = lang.Bytes,
            });
        }

        var toolUsages = await DetectToolsFromRootFilesAsync(repo, cancellationToken);
        usages.AddRange(toolUsages);

        logger.LogDebug("Repositório {Repo}: {Count} tecnologias identificadas", repo.Name, usages.Count);

        return usages;
    }

    private async Task<List<TechnologyUsage>> DetectToolsFromRootFilesAsync(
        Repository repo,
        CancellationToken cancellationToken)
    {
        List<string> rootFiles;

        try
        {
            rootFiles = await FetchRootFileNamesAsync(repo, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Não foi possível listar arquivos raiz de {Repo}. Pulando detecção de ferramentas.", repo.Name);
            return [];
        }

        var usages = new List<TechnologyUsage>();

        foreach (var (fileName, technology) in TechnologyDetector.FileToTechnology)
        {
            if (rootFiles.Any(f => MatchesPattern(f, fileName)))
            {
                usages.Add(new TechnologyUsage
                {
                    Repository = repo,
                    Technology = technology,
                    IsPrimary = false,
                    Bytes = null,
                });
            }
        }

        return usages;
    }

    private async Task<List<string>> FetchRootFileNamesAsync(
        Repository repo,
        CancellationToken cancellationToken)
    {
        var path = $"repos/{repo.FullName}/contents/";
        var response = await client.GetRestAsync(path, cancellationToken);

        return response.EnumerateArray()
            .Where(item =>
            {
                var type = item.TryGetProperty("type", out var t) ? t.GetString() : null;
                return type == "file" || type == "dir";
            })
            .Select(item => item.GetProperty("name").GetString()!)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToList();
    }

    private static bool MatchesPattern(string fileName, string pattern)
    {
        if (pattern.StartsWith("*."))
        {
            var ext = pattern[1..];
            return fileName.EndsWith(ext, StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(fileName, pattern, StringComparison.OrdinalIgnoreCase);
    }
}