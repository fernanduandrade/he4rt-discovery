namespace He4rtDiscovery.Domain.Entities;

public sealed class ModuleContribution
{
    public Person Contributor { get; init; } = null!;
    public Module Module { get; init; } = null!;
    public int Changes { get; init; }
    public int FilesChanged { get; init; }
    public DateTimeOffset LastActivity { get; init; }
}
