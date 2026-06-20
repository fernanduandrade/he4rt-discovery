namespace He4rtDiscovery.Domain.Entities;

public sealed class TechnologyUsage
{
    public Repository Repository { get; init; } = null!;
    public Technology Technology { get; init; } = null!;
    public bool IsPrimary { get; init; }
    public long? Bytes { get; init; }
}