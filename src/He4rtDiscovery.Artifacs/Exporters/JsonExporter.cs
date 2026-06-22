using He4rtDiscovery.Artifacs.Queries;
using He4rtDiscovery.Graph.Client;
using Microsoft.Extensions.Logging;
using Neo4j.Driver;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace He4rtDiscovery.Artifacs.Exporters;

public sealed class JsonExporter(
    Neo4jClient neo4j,
    ArtifactSettings settings,
    ILogger<JsonExporter> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task ExportAsync(CancellationToken cancellationToken = default)
    {
        var dir = EnsureOutputDirectory();

        logger.LogInformation("Exportando artefatos JSON para {Dir}", dir);

        await ExportDiscoveryGraphAsync(dir, cancellationToken);
        await ExportCommunityGraphAsync(dir, cancellationToken);
        await ExportSummaryAsync(dir, cancellationToken);
        await CopyVisualizationAsync(dir, cancellationToken);

        logger.LogInformation("Exportação JSON concluída");
    }

    private async Task ExportDiscoveryGraphAsync(string dir, CancellationToken ct)
    {
        var personRecords = await neo4j.QueryAsync(ArtifactQueries.PersonNodes, cancellationToken: ct);
        var repoRecords = await neo4j.QueryAsync(ArtifactQueries.Repositories, cancellationToken: ct);
        var techRecords = await neo4j.QueryAsync(ArtifactQueries.Technologies, cancellationToken: ct);
        var moduleRecords = await neo4j.QueryAsync(ArtifactQueries.Modules, cancellationToken: ct);
        var contributionRecords = await neo4j.QueryAsync(ArtifactQueries.Contributions, cancellationToken: ct);
        var moduleContribRecords = await neo4j.QueryAsync(ArtifactQueries.ModuleContributions, cancellationToken: ct);
        var repoTechRecords = await neo4j.QueryAsync(ArtifactQueries.RepositoryTechnologies, cancellationToken: ct);
        var personTechRecords = await neo4j.QueryAsync(ArtifactQueries.PersonTechnologies, cancellationToken: ct);
        var interactionRecords = await neo4j.QueryAsync(ArtifactQueries.Interactions, cancellationToken: ct);
        var busFactorRecords = await neo4j.QueryAsync(ArtifactQueries.BusFactor, cancellationToken: ct);

        var people = personRecords.Select(MapPerson).ToList();
        var repositories = repoRecords.Select(MapRepository).ToList();
        var technologies = techRecords.Select(MapTechnology).ToList();
        var modules = moduleRecords.Select(MapModule).ToList();
        var contributions = contributionRecords.Select(MapContribution).ToList();
        var moduleContributions = moduleContribRecords.Select(MapModuleContribution).ToList();
        var repositoryTechnologies = repoTechRecords.Select(MapRepositoryTechnology).ToList();
        var personTechnologies = personTechRecords.Select(MapPersonTechnology).ToList();
        var interactions = interactionRecords.Select(MapInteraction).ToList();
        var busFactor = busFactorRecords.Select(MapBusFactor).ToList();

        var graph = BuildUnifiedGraph(
            people, repositories, technologies, modules,
            contributions, moduleContributions, repositoryTechnologies,
            personTechnologies, interactions);

        var discovery = new DiscoveryGraph(
            GeneratedAt: DateTimeOffset.UtcNow.ToString("o"),
            Summary: new DiscoverySummary(
                ActiveRepos: repositories.Count(r => !r.IsArchived),
                ArchivedRepos: repositories.Count(r => r.IsArchived),
                TotalPeople: people.Count,
                TotalRepositories: repositories.Count,
                TotalTechnologies: technologies.Count,
                TotalModules: modules.Count,
                TotalContributions: contributions.Count,
                TotalInteractions: interactions.Count,
                ModulesAtRisk: busFactor.Count(m => m.IsAtRisk)),
            People: people,
            Repositories: repositories,
            Technologies: technologies,
            Modules: modules,
            Contributions: contributions,
            ModuleContributions: moduleContributions,
            RepositoryTechnologies: repositoryTechnologies,
            PersonTechnologies: personTechnologies,
            Interactions: interactions,
            BusFactor: busFactor,
            Graph: graph);

        var json = JsonSerializer.Serialize(discovery, JsonOptions);
        await WriteAsync(Path.Combine(dir, "discovery.json"), json, ct);

        logger.LogInformation(
            "discovery.json → {People} pessoas, {Repos} repos, {Modules} módulos, {Nodes} nós, {Edges} arestas",
            people.Count,
            repositories.Count,
            modules.Count,
            graph.Nodes.Count,
            graph.Edges.Count);
    }

    private async Task ExportCommunityGraphAsync(string dir, CancellationToken ct)
    {
        var personRecords = await neo4j.QueryAsync(ArtifactQueries.PersonNodes, cancellationToken: ct);
        var interactions = await neo4j.QueryAsync(ArtifactQueries.Interactions, cancellationToken: ct);

        var nodes = personRecords.Select(r => new PersonNode(
            Id: r["login"].As<string>(),
            Name: r["name"].As<string?>(),
            AvatarUrl: r["avatarUrl"].As<string?>(),
            Company: r["company"].As<string?>(),
            Location: r["location"].As<string?>(),
            ProfileUrl: r["profileUrl"].As<string?>(),
            TotalCommits: r["totalCommits"].As<long?>() ?? 0,
            Repositories: r["repositories"].As<long?>() ?? 0
        )).ToList();

        var edges = interactions.Select(r => new InteractionEdge(
            Source: r["loginA"].As<string>(),
            Target: r["loginB"].As<string>(),
            Weight: r["weight"].As<long?>() ?? 0,
            Reviews: r["reviews"].As<long?>() ?? 0,
            Comments: r["comments"].As<long?>() ?? 0,
            LastActivity: FromUnixSeconds(r["lastActivity"].As<long?>())
        )).ToList();

        var graph = new CommunityGraph(nodes, edges);
        var json = JsonSerializer.Serialize(graph, JsonOptions);

        await WriteAsync(Path.Combine(dir, "community.json"), json, ct);

        logger.LogInformation(
            "community.json → {Nodes} nós, {Edges} arestas",
            nodes.Count,
            edges.Count);
    }

    private async Task ExportSummaryAsync(string dir, CancellationToken ct)
    {
        var repoRecords = await neo4j.QueryAsync(ArtifactQueries.Repositories, cancellationToken: ct);
        var techRecords = await neo4j.QueryAsync(ArtifactQueries.Technologies, cancellationToken: ct);
        var topContribs = await neo4j.QueryAsync(ArtifactQueries.TopContributors, cancellationToken: ct);
        var busFactor = await neo4j.QueryAsync(ArtifactQueries.BusFactor, cancellationToken: ct);

        var summary = new OrganizationSummary(
            GeneratedAt: DateTimeOffset.UtcNow.ToString("o"),
            ActiveRepos: repoRecords.Count(r => !r["isArchived"].As<bool>()),
            ArchivedRepos: repoRecords.Count(r => r["isArchived"].As<bool>()),
            TotalContributors: topContribs.Count,
            TotalTechnologies: techRecords.Count,
            ModulesAtRisk: busFactor.Count(r => r["isAtRisk"].As<bool>()),
            TopContributors: topContribs.Take(10).Select(r => new ContributorSummary(
                Login: r["login"].As<string>(),
                Name: r["name"].As<string?>(),
                TotalCommits: r["totalCommits"].As<long?>() ?? 0,
                Repositories: r["repositories"].As<long?>() ?? 0
            )).ToList(),
            TopTechnologies: techRecords.Take(10).Select(r => new TechnologySummary(
                Name: r["name"].As<string>(),
                Category: r["category"].As<string?>(),
                Repositories: r["repositories"].As<long?>() ?? 0
            )).ToList()
        );

        var json = JsonSerializer.Serialize(summary, JsonOptions);
        await WriteAsync(Path.Combine(dir, "summary.json"), json, ct);

        logger.LogInformation("summary.json gerado com sucesso");
    }

    private async Task CopyVisualizationAsync(string dir, CancellationToken ct)
    {
        var sourcePath = ResolveVisualizationPath();
        if (sourcePath is null)
        {
            logger.LogWarning("index.html de visualização não encontrado — pulando cópia");
            return;
        }

        var destPath = Path.Combine(dir, "index.html");
        await using var source = File.OpenRead(sourcePath);
        await using var dest = File.Create(destPath);
        await source.CopyToAsync(dest, ct);

        logger.LogInformation("index.html copiado para {Dir}", dir);
    }

    private static string? ResolveVisualizationPath()
    {
        var assemblyDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        if (assemblyDir is null) return null;

        var candidates = new[]
        {
            Path.Combine(assemblyDir, "Visualization", "index.html"),
            Path.Combine(AppContext.BaseDirectory, "Visualization", "index.html"),
            Path.GetFullPath(Path.Combine(assemblyDir, "..", "..", "..", "Visualization", "index.html")),
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    private static UnifiedGraph BuildUnifiedGraph(
        List<PersonExport> people,
        List<RepositoryExport> repositories,
        List<TechnologyExport> technologies,
        List<ModuleExport> modules,
        List<ContributionExport> contributions,
        List<ModuleContributionExport> moduleContributions,
        List<RepositoryTechnologyExport> repositoryTechnologies,
        List<PersonTechnologyExport> personTechnologies,
        List<InteractionExport> interactions)
    {
        var nodes = new List<GraphNode>();
        var edges = new List<GraphEdge>();

        foreach (var person in people)
        {
            nodes.Add(new GraphNode(
                Id: $"person:{person.Login}",
                Type: "person",
                Label: person.Name ?? person.Login,
                Login: person.Login,
                AvatarUrl: person.AvatarUrl,
                TotalCommits: person.TotalCommits,
                Repositories: person.Repositories));
        }

        foreach (var repo in repositories)
        {
            nodes.Add(new GraphNode(
                Id: $"repo:{repo.FullName}",
                Type: "repository",
                Label: repo.Name,
                FullName: repo.FullName,
                PrimaryLanguage: repo.PrimaryLanguage,
                IsArchived: repo.IsArchived,
                Contributors: repo.Contributors,
                StarCount: repo.StarCount));
        }

        foreach (var tech in technologies)
        {
            nodes.Add(new GraphNode(
                Id: $"tech:{tech.Name}",
                Type: "technology",
                Label: tech.Name,
                Category: tech.Category,
                Repositories: tech.Repositories));
        }

        foreach (var module in modules)
        {
            nodes.Add(new GraphNode(
                Id: $"module:{module.Id}",
                Type: "module",
                Label: module.Name,
                Path: module.Path,
                Repository: module.Repository,
                Contributors: module.Contributors,
                IsAtRisk: module.Contributors == 1));
        }

        foreach (var c in contributions)
        {
            edges.Add(new GraphEdge(
                Source: $"person:{c.Person}",
                Target: $"repo:{c.Repository}",
                Type: "contributed_to",
                Weight: c.Commits,
                Commits: c.Commits));
        }

        foreach (var mc in moduleContributions)
        {
            edges.Add(new GraphEdge(
                Source: $"person:{mc.Person}",
                Target: $"module:{mc.ModuleId}",
                Type: "modified",
                Weight: mc.Changes,
                Changes: mc.Changes,
                LastActivity: FromUnixSeconds(mc.LastActivityUnix)));
        }

        foreach (var rt in repositoryTechnologies)
        {
            edges.Add(new GraphEdge(
                Source: $"repo:{rt.Repository}",
                Target: $"tech:{rt.Technology}",
                Type: "uses",
                Weight: rt.Bytes ?? 1,
                IsPrimary: rt.IsPrimary));
        }

        foreach (var pt in personTechnologies.Where(pt => pt.Commits > 0))
        {
            edges.Add(new GraphEdge(
                Source: $"person:{pt.Person}",
                Target: $"tech:{pt.Technology}",
                Type: "experienced_in",
                Weight: pt.Commits,
                Commits: pt.Commits,
                Repositories: pt.Repositories));
        }

        foreach (var i in interactions)
        {
            edges.Add(new GraphEdge(
                Source: $"person:{i.Source}",
                Target: $"person:{i.Target}",
                Type: "interacted_with",
                Weight: i.Weight,
                Reviews: i.Reviews,
                Comments: i.Comments,
                LastActivity: i.LastActivity));
        }

        foreach (var module in modules)
        {
            edges.Add(new GraphEdge(
                Source: $"module:{module.Id}",
                Target: $"repo:{module.Repository}",
                Type: "part_of",
                Weight: 1));
        }

        return new UnifiedGraph(nodes, edges);
    }

    private static PersonExport MapPerson(IRecord r) => new(
        Login: r["login"].As<string>(),
        Name: r["name"].As<string?>(),
        Email: r["email"].As<string?>(),
        AvatarUrl: r["avatarUrl"].As<string?>(),
        Company: r["company"].As<string?>(),
        Location: r["location"].As<string?>(),
        Bio: r["bio"].As<string?>(),
        ProfileUrl: r["profileUrl"].As<string?>(),
        TotalCommits: r["totalCommits"].As<long?>() ?? 0,
        Repositories: r["repositories"].As<long?>() ?? 0);

    private static RepositoryExport MapRepository(IRecord r) => new(
        Name: r["name"].As<string>(),
        FullName: r["fullName"].As<string>(),
        Description: r["description"].As<string?>(),
        PrimaryLanguage: r["primaryLanguage"].As<string?>(),
        IsArchived: r["isArchived"].As<bool>(),
        StarCount: r["starCount"].As<int>(),
        ForkCount: r["forkCount"].As<int>(),
        Contributors: r["contributors"].As<long>(),
        Modules: r["modules"].As<long>(),
        Url: r["url"].As<string>(),
        UpdatedAt: FromUnixSeconds(r["updatedAt"].As<long?>()));

    private static TechnologyExport MapTechnology(IRecord r) => new(
        Name: r["name"].As<string>(),
        Category: r["category"].As<string?>(),
        Repositories: r["repositories"].As<long>(),
        PrimaryCount: r["primaryCount"].As<long>(),
        TotalBytes: r["totalBytes"].As<long>());

    private static ModuleExport MapModule(IRecord r) => new(
        Id: r["id"].As<string>(),
        Name: r["name"].As<string>(),
        Path: r["path"].As<string>(),
        Repository: r["repository"].As<string>(),
        Contributors: r["contributors"].As<long>(),
        LastActivity: FromUnixSeconds(r["lastActivity"].As<long?>()));

    private static ContributionExport MapContribution(IRecord r) => new(
        Person: r["person"].As<string>(),
        Repository: r["repository"].As<string>(),
        RepositoryName: r["repositoryName"].As<string>(),
        Commits: r["commits"].As<long>());

    private static ModuleContributionExport MapModuleContribution(IRecord r) => new(
        Person: r["person"].As<string>(),
        ModuleId: r["moduleId"].As<string>(),
        Module: r["module"].As<string>(),
        Path: r["path"].As<string>(),
        Repository: r["repository"].As<string>(),
        Changes: r["changes"].As<long>(),
        FilesChanged: r["filesChanged"].As<long>(),
        LastActivityUnix: r["lastActivity"].As<long?>(),
        LastActivity: FromUnixSeconds(r["lastActivity"].As<long?>()));

    private static RepositoryTechnologyExport MapRepositoryTechnology(IRecord r) => new(
        Repository: r["repository"].As<string>(),
        Technology: r["technology"].As<string>(),
        Category: r["category"].As<string?>(),
        IsPrimary: r["isPrimary"].As<bool>(),
        Bytes: r["bytes"].As<long?>());

    private static PersonTechnologyExport MapPersonTechnology(IRecord r) => new(
        Person: r["person"].As<string>(),
        Technology: r["technology"].As<string>(),
        Category: r["category"].As<string?>(),
        Repositories: r["repositories"].As<long>(),
        Commits: r["commits"].As<long>());

    private static InteractionExport MapInteraction(IRecord r) => new(
        Source: r["loginA"].As<string>(),
        Target: r["loginB"].As<string>(),
        Weight: r["weight"].As<long?>() ?? 0,
        Reviews: r["reviews"].As<long?>() ?? 0,
        Comments: r["comments"].As<long?>() ?? 0,
        LastActivity: FromUnixSeconds(r["lastActivity"].As<long?>()));

    private static BusFactorExport MapBusFactor(IRecord r) => new(
        Repository: r["repository"].As<string>(),
        Module: r["module"].As<string>(),
        Path: r["path"].As<string>(),
        Contributors: r["contributors"].As<long>(),
        IsAtRisk: r["isAtRisk"].As<bool>(),
        LastActivity: FromUnixSeconds(r["lastActivity"].As<long?>()));

    private string EnsureOutputDirectory()
    {
        var dir = Path.GetFullPath(settings.OutputDirectory);
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static async Task WriteAsync(string path, string content, CancellationToken ct) =>
        await File.WriteAllTextAsync(path, content, ct);

    private static string? FromUnixSeconds(long? unix) =>
        unix.HasValue
            ? DateTimeOffset.FromUnixTimeSeconds(unix.Value).ToString("yyyy-MM-dd")
            : null;

    private sealed record DiscoveryGraph(
        string GeneratedAt,
        DiscoverySummary Summary,
        List<PersonExport> People,
        List<RepositoryExport> Repositories,
        List<TechnologyExport> Technologies,
        List<ModuleExport> Modules,
        List<ContributionExport> Contributions,
        List<ModuleContributionExport> ModuleContributions,
        List<RepositoryTechnologyExport> RepositoryTechnologies,
        List<PersonTechnologyExport> PersonTechnologies,
        List<InteractionExport> Interactions,
        List<BusFactorExport> BusFactor,
        UnifiedGraph Graph);

    private sealed record DiscoverySummary(
        int ActiveRepos,
        int ArchivedRepos,
        int TotalPeople,
        int TotalRepositories,
        int TotalTechnologies,
        int TotalModules,
        int TotalContributions,
        int TotalInteractions,
        int ModulesAtRisk);

    private sealed record PersonExport(
        string Login,
        string? Name,
        string? Email,
        string? AvatarUrl,
        string? Company,
        string? Location,
        string? Bio,
        string? ProfileUrl,
        long TotalCommits,
        long Repositories);

    private sealed record RepositoryExport(
        string Name,
        string FullName,
        string? Description,
        string? PrimaryLanguage,
        bool IsArchived,
        int StarCount,
        int ForkCount,
        long Contributors,
        long Modules,
        string Url,
        string? UpdatedAt);

    private sealed record TechnologyExport(
        string Name,
        string? Category,
        long Repositories,
        long PrimaryCount,
        long TotalBytes);

    private sealed record ModuleExport(
        string Id,
        string Name,
        string Path,
        string Repository,
        long Contributors,
        string? LastActivity);

    private sealed record ContributionExport(
        string Person,
        string Repository,
        string RepositoryName,
        long Commits);

    private sealed record ModuleContributionExport(
        string Person,
        string ModuleId,
        string Module,
        string Path,
        string Repository,
        long Changes,
        long FilesChanged,
        long? LastActivityUnix,
        string? LastActivity);

    private sealed record RepositoryTechnologyExport(
        string Repository,
        string Technology,
        string? Category,
        bool IsPrimary,
        long? Bytes);

    private sealed record PersonTechnologyExport(
        string Person,
        string Technology,
        string? Category,
        long Repositories,
        long Commits);

    private sealed record InteractionExport(
        string Source,
        string Target,
        long Weight,
        long Reviews,
        long Comments,
        string? LastActivity);

    private sealed record BusFactorExport(
        string Repository,
        string Module,
        string Path,
        long Contributors,
        bool IsAtRisk,
        string? LastActivity);

    private sealed record UnifiedGraph(
        List<GraphNode> Nodes,
        List<GraphEdge> Edges);

    private sealed record GraphNode(
        string Id,
        string Type,
        string Label,
        string? Login = null,
        string? AvatarUrl = null,
        long? TotalCommits = null,
        long? Repositories = null,
        string? FullName = null,
        string? PrimaryLanguage = null,
        bool? IsArchived = null,
        long? Contributors = null,
        int? StarCount = null,
        string? Category = null,
        string? Path = null,
        string? Repository = null,
        bool? IsAtRisk = null);

    private sealed record GraphEdge(
        string Source,
        string Target,
        string Type,
        long Weight,
        long? Commits = null,
        long? Changes = null,
        bool? IsPrimary = null,
        long? Reviews = null,
        long? Comments = null,
        string? LastActivity = null,
        long? Repositories = null);

    private sealed record CommunityGraph(
        List<PersonNode> Nodes,
        List<InteractionEdge> Edges);

    private sealed record PersonNode(
        string Id,
        string? Name,
        string? AvatarUrl,
        string? Company,
        string? Location,
        string? ProfileUrl,
        long TotalCommits,
        long Repositories);

    private sealed record InteractionEdge(
        string Source,
        string Target,
        long Weight,
        long Reviews,
        long Comments,
        string? LastActivity);

    private sealed record OrganizationSummary(
        string GeneratedAt,
        int ActiveRepos,
        int ArchivedRepos,
        int TotalContributors,
        int TotalTechnologies,
        int ModulesAtRisk,
        List<ContributorSummary> TopContributors,
        List<TechnologySummary> TopTechnologies);

    private sealed record ContributorSummary(
        string Login,
        string? Name,
        long TotalCommits,
        long Repositories);

    private sealed record TechnologySummary(
        string Name,
        string? Category,
        long Repositories);
}
