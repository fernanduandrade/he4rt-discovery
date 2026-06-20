namespace He4rtDiscovery.Domain.Options;

public class Neo4jSettings
{
    public const string Section = "Neo4j";
    public string Uri { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
