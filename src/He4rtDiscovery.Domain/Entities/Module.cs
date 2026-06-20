namespace He4rtDiscovery.Domain.Entities;

public sealed class Module
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Path { get; init; } = string.Empty;

    public string RepositoryFullName { get; init; } = string.Empty;
}
