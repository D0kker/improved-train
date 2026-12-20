using System.Text.Json;
using LolAnalyzer.Application.Champions;
using LolAnalyzer.Infrastructure.Champions;
using Npgsql;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class PostgreSqlChampionInsightFilterOptionsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact(Skip = "Opt-in isolated PostgreSQL only.", SkipUnless = nameof(PostgreSqlChampionSkillOrderTests.IsPostgresEnabled),
        SkipType = typeof(PostgreSqlChampionSkillOrderTests))]
    public async Task AvailableContextsExcludeIneligibleRowsAndDoNotInventRolesForAram()
    {
        var builder = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_CONNECTION")!);
        Assert.EndsWith("_test", builder.Database);
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await using var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", connection, transaction);
        await readOnly.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);

        var sql = PostgreSqlChampionInsightFilterOptionsDataSource.Sql
            .Replace("build_intelligence.matches", "fixture_matches", StringComparison.Ordinal)
            .Replace("build_intelligence.participants", "fixture_participants", StringComparison.Ordinal);
        await using var command = new NpgsqlCommand("WITH " + Fixtures + sql[5..], connection, transaction);
        command.Parameters.AddWithValue("champion", 99);
        var result = JsonSerializer.Deserialize<ChampionInsightFilterOptions>(
            (string)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!, JsonOptions)!;

        Assert.Equal(99, result.ChampionId);
        Assert.Equal(4, result.Contexts.Count);
        var sr = Assert.Single(result.Contexts, x => x.QueueId == 420 && x.Patch == "16.24" && x.Region == "la1");
        Assert.True(sr.HasLaneRoles);
        Assert.Equal("UTILITY", Assert.Single(sr.Roles).Role);
        var aram = Assert.Single(result.Contexts, x => x.QueueId == 450);
        Assert.False(aram.HasLaneRoles);
        Assert.Empty(aram.Roles);
        Assert.All(result.Contexts, context => Assert.Equal(1, context.Observations));
    }

    private const string Fixtures = """
        fixture_matches AS (
          SELECT id AS match_id,jsonb_build_object('patch',patch,'queueId',queue) AS snapshot,
            region AS platform_region,synthetic AS is_synthetic,complete AS detail_complete,
            CASE WHEN expired THEN now()-interval '1 day' END AS expires_at
          FROM (VALUES ('sr','16.24',420,'la1'),('aram','16.24',450,'la1'),
            ('other-patch','16.23',420,'la1'),('other-region','16.24',420,'na1'),
            ('synthetic','16.24',440,'la1'),('incomplete','16.24',440,'la1'),('expired','16.24',440,'la1'),
            ('QA-filtered','16.24',480,'la1')) raw(id,patch,queue,region)
          CROSS JOIN LATERAL (SELECT raw.id='synthetic' AS synthetic,raw.id<>'incomplete' AS complete,
            raw.id='expired' AS expired)
        ),
        fixture_participants(match_id,participant_id,team_id,champion_id,role,won) AS (VALUES
          ('sr',1,100,99,'SUPPORT',true),('sr',2,100,10,'TOP',false),
          ('aram',3,200,99,'INVALID',true),('aram',4,200,20,'INVALID',false),
          ('other-patch',5,100,99,'UTILITY',true),('other-region',6,100,99,'UTILITY',true),
          ('synthetic',7,100,99,'UTILITY',true),('incomplete',8,100,99,'UTILITY',true),
          ('expired',9,100,99,'UTILITY',true),('QA-filtered',10,100,99,'UTILITY',true)),
        """;
}
