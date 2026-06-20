namespace He4rtDiscovery.Domain.Entities;

public sealed class Contribution
{
    public Person Contributor { get; init; } = null!;
    public Repository Repository { get; init; } = null!;
    public int Commits { get; init; }
}