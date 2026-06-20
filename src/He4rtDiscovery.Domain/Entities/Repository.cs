namespace He4rtDiscovery.Domain.Entities;

public sealed class Repository
{
    public string Name { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string Url { get; init; } = string.Empty;
    public string? PrimaryLanguage { get; init; }
    public bool IsArchived { get; init; }
    public bool IsFork { get; init; }
    public int StarCount { get; init; }
    public int ForkCount { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public DateTimeOffset? PushedAt { get; init; }

    public IReadOnlyList<RepositoryLanguage> Languages { get; init; } = [];
}

public sealed class RepositoryLanguage
{
    public string Name { get; init; } = string.Empty;
    public long Bytes { get; init; }
}