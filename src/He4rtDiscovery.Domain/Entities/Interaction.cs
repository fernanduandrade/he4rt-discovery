namespace He4rtDiscovery.Domain.Entities;

public sealed class Interaction
{
    public string LoginA { get; init; } = string.Empty;
    public string LoginB { get; init; } = string.Empty;
    public int Reviews { get; init; }
    public int Comments { get; init; }
    public int Weight => Reviews + Comments;
    public DateTimeOffset LastActivity { get; init; }

    public static Interaction Create(
        string loginX,
        string loginY,
        int reviews,
        int comments,
        DateTimeOffset lastActivity)
    {
        var (a, b) = string.Compare(loginX, loginY, StringComparison.OrdinalIgnoreCase) <= 0
            ? (loginX, loginY)
            : (loginY, loginX);

        return new Interaction
        {
            LoginA = a,
            LoginB = b,
            Reviews = reviews,
            Comments = comments,
            LastActivity = lastActivity,
        };
    }
}