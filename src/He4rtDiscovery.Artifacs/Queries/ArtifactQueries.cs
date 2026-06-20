namespace He4rtDiscovery.Artifacs.Queries;

internal static class ArtifactQueries
{
    public const string Repositories = """
        MATCH (r:Repository)
        OPTIONAL MATCH (r)<-[:CONTRIBUTED_TO]-(p:Person)
        OPTIONAL MATCH (r)<-[:PART_OF]-(m:Module)
        RETURN r.name            AS name,
               r.fullName        AS fullName,
               r.description     AS description,
               r.primaryLanguage AS primaryLanguage,
               r.isArchived      AS isArchived,
               r.starCount       AS starCount,
               r.forkCount       AS forkCount,
               r.url             AS url,
               r.updatedAt       AS updatedAt,
               COUNT(DISTINCT p) AS contributors,
               COUNT(DISTINCT m) AS modules
        ORDER BY r.updatedAt DESC
        """;

    public const string TopContributors = """
        MATCH (p:Person)-[c:CONTRIBUTED_TO]->(r:Repository)
        WHERE NOT r.isArchived
        RETURN p.login           AS login,
               p.name            AS name,
               p.company         AS company,
               p.location        AS location,
               SUM(c.commits)    AS totalCommits,
               COUNT(DISTINCT r) AS repositories
        ORDER BY totalCommits DESC
        """;

    public const string Technologies = """
        MATCH (r:Repository)-[u:USES]->(t:Technology)
        WHERE NOT r.isArchived
        RETURN t.name            AS name,
               t.category        AS category,
               COUNT(DISTINCT r) AS repositories,
               SUM(CASE WHEN u.isPrimary THEN 1 ELSE 0 END) AS primaryCount,
               SUM(COALESCE(u.bytes, 0)) AS totalBytes
        ORDER BY repositories DESC, primaryCount DESC
        """;

    public const string Interactions = """
        MATCH (a:Person)-[i:INTERACTED_WITH]-(b:Person)
        WHERE a.login < b.login
        RETURN a.login      AS loginA,
               b.login      AS loginB,
               i.weight     AS weight,
               i.reviews    AS reviews,
               i.comments   AS comments,
               i.lastActivity AS lastActivity
        ORDER BY i.weight DESC
        """;

    public const string PersonNodes = """
        MATCH (p:Person)
        OPTIONAL MATCH (p)-[c:CONTRIBUTED_TO]->(r:Repository)
        RETURN p.login           AS login,
               p.name            AS name,
               p.company         AS company,
               p.location        AS location,
               p.profileUrl      AS profileUrl,
               SUM(c.commits)    AS totalCommits,
               COUNT(DISTINCT r) AS repositories
        ORDER BY totalCommits DESC
        """;

    public const string BusFactor = """
        MATCH (m:Module)-[:PART_OF]->(r:Repository)
        MATCH (p:Person)-[mod:MODIFIED]->(m)
        WITH r, m,
             COUNT(DISTINCT p)   AS contributors,
             MAX(mod.lastActivity) AS lastActivity
        RETURN r.name         AS repository,
               m.name         AS module,
               m.path         AS path,
               contributors,
               lastActivity,
               CASE WHEN contributors = 1 THEN true ELSE false END AS isAtRisk
        ORDER BY contributors ASC, lastActivity DESC
        """;

    public const string OrganizationSummary = """
        MATCH (r:Repository) WHERE NOT r.isArchived
        WITH COUNT(r) AS activeRepos
        MATCH (p:Person)-[:CONTRIBUTED_TO]->(:Repository)
        WITH activeRepos, COUNT(DISTINCT p) AS totalPeople
        MATCH (:Repository)-[:USES]->(t:Technology)
        WITH activeRepos, totalPeople, COUNT(DISTINCT t) AS totalTechs
        MATCH (:Person)-[:INTERACTED_WITH]-(:Person)
        WITH activeRepos, totalPeople, totalTechs, COUNT(DISTINCT []) AS interactions
        RETURN activeRepos, totalPeople, totalTechs
        """;
}