namespace He4rtDiscovery.Domain.Entities;

public class Person
{
    public string Login { get; init; } = string.Empty;
    public string? Name { get; init; }
    public string? Email { get; init; }
    public string? AvatarUrl { get; init; }
    public string ProfileUrl { get; init; } = string.Empty;
    public string? Company { get; init; }
    public string? Location { get; init; }
    public string? Bio { get; init; }
    public bool IsBot { get; init; }
}
