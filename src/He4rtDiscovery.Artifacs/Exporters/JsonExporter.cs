using He4rtDiscovery.Artifacs.Queries;
using He4rtDiscovery.Graph.Client;
using Microsoft.Extensions.Logging;
using Neo4j.Driver;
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

        await ExportCommunityGraphAsync(dir, cancellationToken);
        await ExportSummaryAsync(dir, cancellationToken);

        logger.LogInformation("Exportação JSON concluída");
    }

    private async Task ExportCommunityGraphAsync(string dir, CancellationToken ct)
    {
        var personRecords = await neo4j.QueryAsync(ArtifactQueries.PersonNodes, cancellationToken: ct);
        var interactions = await neo4j.QueryAsync(ArtifactQueries.Interactions, cancellationToken: ct);
        var contributors = await neo4j.QueryAsync(ArtifactQueries.TopContributors, cancellationToken: ct);

        var nodes = personRecords.Select(r => new PersonNode(
            Id: r["login"].As<string>(),
            Name: r["name"].As<string?>(),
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

    private sealed record CommunityGraph(
        List<PersonNode> Nodes,
        List<InteractionEdge> Edges);

    private sealed record PersonNode(
        string Id,
        string? Name,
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