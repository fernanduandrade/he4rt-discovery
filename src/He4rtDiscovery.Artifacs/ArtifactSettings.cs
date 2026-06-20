namespace He4rtDiscovery.Artifacs;

public sealed class ArtifactSettings
{
    public const string Section = "Artifacts";

    public string OutputDirectory { get; init; } = "./artifacts";
}