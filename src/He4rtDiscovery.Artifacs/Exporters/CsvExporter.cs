using He4rtDiscovery.Artifacs.Queries;
using He4rtDiscovery.Graph.Client;
using Microsoft.Extensions.Logging;
using Neo4j.Driver;
using System;
using System.Collections.Generic;
using System.Text;

namespace He4rtDiscovery.Artifacs.Exporters;

public sealed class CsvExporter(
    Neo4jClient neo4j,
    ArtifactSettings settings,
    ILogger<CsvExporter> logger)
{
    public async Task ExportAsync(CancellationToken cancellationToken = default)
    {
        var dir = EnsureOutputDirectory();

        logger.LogInformation("Exportando artefatos CSV para {Dir}", dir);

        await ExportRepositoriesAsync(dir, cancellationToken);
        await ExportContributorsAsync(dir, cancellationToken);
        await ExportTechnologiesAsync(dir, cancellationToken);
        await ExportInteractionsAsync(dir, cancellationToken);
        await ExportBusFactorAsync(dir, cancellationToken);

        logger.LogInformation("Exportação CSV concluída");
    }

    private async Task ExportRepositoriesAsync(string dir, CancellationToken ct)
    {
        var records = await neo4j.QueryAsync(ArtifactQueries.Repositories, cancellationToken: ct);

        var csv = new StringBuilder();
        csv.AppendLine("name,fullName,description,primaryLanguage,isArchived,starCount,forkCount,contributors,modules,url,updatedAt");

        foreach (var r in records)
        {
            csv.AppendLine(string.Join(',',
                Escape(r["name"].As<string>()),
                Escape(r["fullName"].As<string>()),
                Escape(r["description"].As<string?>()),
                Escape(r["primaryLanguage"].As<string?>()),
                r["isArchived"].As<bool>(),
                r["starCount"].As<int>(),
                r["forkCount"].As<int>(),
                r["contributors"].As<long>(),
                r["modules"].As<long>(),
                Escape(r["url"].As<string>()),
                FromUnixSeconds(r["updatedAt"].As<long?>())
            ));
        }

        await WriteAsync(Path.Combine(dir, "repositories.csv"), csv.ToString(), ct);
        logger.LogInformation("repositories.csv → {Count} linhas", records.Count);
    }

    private async Task ExportContributorsAsync(string dir, CancellationToken ct)
    {
        var records = await neo4j.QueryAsync(ArtifactQueries.TopContributors, cancellationToken: ct);

        var csv = new StringBuilder();
        csv.AppendLine("login,name,company,location,totalCommits,repositories");

        foreach (var r in records)
        {
            csv.AppendLine(string.Join(',',
                Escape(r["login"].As<string>()),
                Escape(r["name"].As<string?>()),
                Escape(r["company"].As<string?>()),
                Escape(r["location"].As<string?>()),
                r["totalCommits"].As<long>(),
                r["repositories"].As<long>()
            ));
        }

        await WriteAsync(Path.Combine(dir, "contributors.csv"), csv.ToString(), ct);
        logger.LogInformation("contributors.csv → {Count} linhas", records.Count);
    }

    private async Task ExportTechnologiesAsync(string dir, CancellationToken ct)
    {
        var records = await neo4j.QueryAsync(ArtifactQueries.Technologies, cancellationToken: ct);

        var csv = new StringBuilder();
        csv.AppendLine("name,category,repositories,primaryCount,totalBytes");

        foreach (var r in records)
        {
            csv.AppendLine(string.Join(',',
                Escape(r["name"].As<string>()),
                Escape(r["category"].As<string?>()),
                r["repositories"].As<long>(),
                r["primaryCount"].As<long>(),
                r["totalBytes"].As<long>()
            ));
        }

        await WriteAsync(Path.Combine(dir, "technologies.csv"), csv.ToString(), ct);
        logger.LogInformation("technologies.csv → {Count} linhas", records.Count);
    }

    private async Task ExportInteractionsAsync(string dir, CancellationToken ct)
    {
        var records = await neo4j.QueryAsync(ArtifactQueries.Interactions, cancellationToken: ct);

        var csv = new StringBuilder();
        csv.AppendLine("loginA,loginB,weight,reviews,comments,lastActivity");

        foreach (var r in records)
        {
            csv.AppendLine(string.Join(',',
                Escape(r["loginA"].As<string>()),
                Escape(r["loginB"].As<string>()),
                r["weight"].As<long>(),
                r["reviews"].As<long?>() ?? 0,
                r["comments"].As<long?>() ?? 0,
                FromUnixSeconds(r["lastActivity"].As<long?>())
            ));
        }

        await WriteAsync(Path.Combine(dir, "interactions.csv"), csv.ToString(), ct);
        logger.LogInformation("interactions.csv → {Count} linhas", records.Count);
    }

    private async Task ExportBusFactorAsync(string dir, CancellationToken ct)
    {
        var records = await neo4j.QueryAsync(ArtifactQueries.BusFactor, cancellationToken: ct);

        var csv = new StringBuilder();
        csv.AppendLine("repository,module,path,contributors,isAtRisk,lastActivity");

        foreach (var r in records)
        {
            csv.AppendLine(string.Join(',',
                Escape(r["repository"].As<string>()),
                Escape(r["module"].As<string>()),
                Escape(r["path"].As<string>()),
                r["contributors"].As<long>(),
                r["isAtRisk"].As<bool>(),
                FromUnixSeconds(r["lastActivity"].As<long?>())
            ));
        }

        await WriteAsync(Path.Combine(dir, "bus-factor.csv"), csv.ToString(), ct);
        logger.LogInformation("bus-factor.csv → {Count} linhas", records.Count);
    }

    private string EnsureOutputDirectory()
    {
        var dir = Path.GetFullPath(settings.OutputDirectory);
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static async Task WriteAsync(string path, string content, CancellationToken ct) =>
        await File.WriteAllTextAsync(path, content, Encoding.UTF8, ct);

    private static string Escape(string? value)
    {
        if (value is null) return string.Empty;
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }

    private static string FromUnixSeconds(long? unix) =>
        unix.HasValue
            ? DateTimeOffset.FromUnixTimeSeconds(unix.Value).ToString("yyyy-MM-dd")
            : string.Empty;
}