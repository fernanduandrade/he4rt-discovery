namespace He4rtDiscovery.Domain.Options;

public class GitHubSettings
{
    public const string Section = "GitHub";
    public string BaseUrl { get; set; } = "https://api.github.com";
    public string Token { get; set; } = string.Empty;
    public string Organization { get; set; } = string.Empty;
}
