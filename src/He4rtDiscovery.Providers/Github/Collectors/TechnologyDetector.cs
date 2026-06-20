using He4rtDiscovery.Domain.Entities;

namespace He4rtDiscovery.Providers.Github.Collectors;

internal static class TechnologyDetector
{
    public static readonly IReadOnlyDictionary<string, Technology> FileToTechnology =
        new Dictionary<string, Technology>(StringComparer.OrdinalIgnoreCase)
        {
            ["package.json"] = Tech("Node.js", TechnologyCategory.Platform),
            ["package-lock.json"] = Tech("npm", TechnologyCategory.Tool),
            ["yarn.lock"] = Tech("Yarn", TechnologyCategory.Tool),
            ["pnpm-lock.yaml"] = Tech("pnpm", TechnologyCategory.Tool),
            ["bun.lockb"] = Tech("Bun", TechnologyCategory.Platform),
            ["deno.json"] = Tech("Deno", TechnologyCategory.Platform),
            ["deno.jsonc"] = Tech("Deno", TechnologyCategory.Platform),

            ["*.csproj"] = Tech(".NET", TechnologyCategory.Platform),
            ["*.sln"] = Tech(".NET", TechnologyCategory.Platform),
            ["global.json"] = Tech(".NET", TechnologyCategory.Tool),
            ["nuget.config"] = Tech("NuGet", TechnologyCategory.Tool),

            ["pom.xml"] = Tech("Maven", TechnologyCategory.Tool),
            ["build.gradle"] = Tech("Gradle", TechnologyCategory.Tool),
            ["build.gradle.kts"] = Tech("Gradle", TechnologyCategory.Tool),

            ["requirements.txt"] = Tech("Python", TechnologyCategory.Language),
            ["pyproject.toml"] = Tech("Python", TechnologyCategory.Language),
            ["Pipfile"] = Tech("Pipenv", TechnologyCategory.Tool),
            ["poetry.lock"] = Tech("Poetry", TechnologyCategory.Tool),

            ["go.mod"] = Tech("Go", TechnologyCategory.Language),
            ["go.sum"] = Tech("Go", TechnologyCategory.Language),

            ["Cargo.toml"] = Tech("Rust", TechnologyCategory.Language),
            ["Cargo.lock"] = Tech("Rust", TechnologyCategory.Language),

            ["Gemfile"] = Tech("Ruby", TechnologyCategory.Language),
            ["Gemfile.lock"] = Tech("Bundler", TechnologyCategory.Tool),

            ["composer.json"] = Tech("PHP", TechnologyCategory.Language),
            ["composer.lock"] = Tech("Composer", TechnologyCategory.Tool),

            ["Dockerfile"] = Tech("Docker", TechnologyCategory.Tool),
            ["docker-compose.yml"] = Tech("Docker", TechnologyCategory.Tool),
            ["docker-compose.yaml"] = Tech("Docker", TechnologyCategory.Tool),
            [".terraform"] = Tech("Terraform", TechnologyCategory.Tool),
            ["terraform.tf"] = Tech("Terraform", TechnologyCategory.Tool),
            ["ansible.cfg"] = Tech("Ansible", TechnologyCategory.Tool),
            ["Makefile"] = Tech("Make", TechnologyCategory.Tool),

            [".github"] = Tech("GitHub Actions", TechnologyCategory.Tool),
            [".gitlab-ci.yml"] = Tech("GitLab CI", TechnologyCategory.Tool),
            ["Jenkinsfile"] = Tech("Jenkins", TechnologyCategory.Tool),
            [".circleci"] = Tech("CircleCI", TechnologyCategory.Tool),

            ["next.config.js"] = Tech("Next.js", TechnologyCategory.Framework),
            ["next.config.ts"] = Tech("Next.js", TechnologyCategory.Framework),
            ["nuxt.config.ts"] = Tech("Nuxt", TechnologyCategory.Framework),
            ["nuxt.config.js"] = Tech("Nuxt", TechnologyCategory.Framework),
            ["vite.config.ts"] = Tech("Vite", TechnologyCategory.Tool),
            ["vite.config.js"] = Tech("Vite", TechnologyCategory.Tool),
            ["astro.config.mjs"] = Tech("Astro", TechnologyCategory.Framework),
            ["svelte.config.js"] = Tech("Svelte", TechnologyCategory.Framework),
            ["remix.config.js"] = Tech("Remix", TechnologyCategory.Framework),

            ["pubspec.yaml"] = Tech("Flutter", TechnologyCategory.Framework),
            ["*.xcodeproj"] = Tech("iOS", TechnologyCategory.Platform),
        };

    private static Technology Tech(string name, TechnologyCategory category) =>
        new() { Name = name, Category = category };
}