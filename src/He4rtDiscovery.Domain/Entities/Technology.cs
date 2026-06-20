namespace He4rtDiscovery.Domain.Entities;

public sealed class Technology
{
    public string Name { get; init; } = string.Empty;
    public TechnologyCategory Category { get; init; }
}

public enum TechnologyCategory
{
    Language,
    Framework,
    Tool,
    Platform,
    Unknown,
}