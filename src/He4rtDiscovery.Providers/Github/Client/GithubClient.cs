using He4rtDiscovery.Domain.Options;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace He4rtDiscovery.Providers.Github.Client;

public sealed class GitHubClient(HttpClient httpClient, ILogger<GitHubClient> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<JsonElement> QueryAsync(string query, object? variables = null, CancellationToken cancellationToken = default)
    {
        var payload = new { query, variables };

        logger.LogDebug("Enviando query GraphQL para GitHub");

        var response = await httpClient.PostAsJsonAsync("graphql", payload, cancellationToken);
        response.EnsureSuccessStatusCode();

        var document = await JsonSerializer.DeserializeAsync<JsonDocument>(
            await response.Content.ReadAsStreamAsync(cancellationToken),
            JsonOptions,
            cancellationToken
        ) ?? throw new InvalidOperationException("Resposta vazia da API GraphQL do GitHub.");

        if (document.RootElement.TryGetProperty("errors", out var errors))
        {
            var errorMessage = errors.GetRawText();
            logger.LogError("GitHub GraphQL retornou erros: {Errors}", errorMessage);
            throw new InvalidOperationException($"GitHub GraphQL errors: {errorMessage}");
        }

        return document.RootElement.GetProperty("data");
    }

    public async Task<JsonElement> GetRestAsync(string path, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Chamando REST endpoint: {Path}", path);

        var response = await httpClient.GetAsync(path, cancellationToken);
        response.EnsureSuccessStatusCode();

        var document = await JsonSerializer.DeserializeAsync<JsonDocument>(
            await response.Content.ReadAsStreamAsync(cancellationToken),
            JsonOptions,
            cancellationToken
        ) ?? throw new InvalidOperationException($"Resposta vazia do endpoint REST: {path}");

        return document.RootElement;
    }

    public static void Configure(HttpClient client, GitHubSettings settings)
    {
        client.BaseAddress = new Uri("https://api.github.com/");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", settings.Token);
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("He4rtDiscovery", "1.0"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
    }
}