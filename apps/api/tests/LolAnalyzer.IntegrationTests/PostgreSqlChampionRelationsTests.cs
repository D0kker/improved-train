using System.Text.Json;
using LolAnalyzer.Application.Champions;
using LolAnalyzer.Infrastructure.Champions;
using Npgsql;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class PostgreSqlChampionRelationsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    [Fact(Skip = "Opt-in isolated PostgreSQL only.", SkipUnless = nameof(PostgreSqlChampionSkillOrderTests.IsPostgresEnabled),
        SkipType = typeof(PostgreSqlChampionSkillOrderTests))]
    public async Task ExactContextAndUnambiguousReciprocalRivalsAndAllies()
    {
        var builder = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_CONNECTION")!);
        Assert.EndsWith("_test", builder.Database);
        var token = TestContext.Current.CancellationToken;
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync(token);
        await using var transaction = await connection.BeginTransactionAsync(token);
        await using var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", connection, transaction);
        await readOnly.ExecuteNonQueryAsync(token);
        var sql = PostgreSqlChampionRelationsDataSource.Sql
            .Replace("build_intelligence.matches", "fixture_matches", StringComparison.Ordinal)
            .Replace("build_intelligence.participants", "fixture_participants", StringComparison.Ordinal);
        await using var command = new NpgsqlCommand("WITH " + Fixtures + sql[5..], connection, transaction);
        command.Parameters.AddWithValue("champion", 804);
        command.Parameters.AddWithValue("role", "BOTTOM");
        command.Parameters.AddWithValue("patch", "16.24");
        command.Parameters.AddWithValue("queue", 420);
        command.Parameters.AddWithValue("region", "la1");
        var result = JsonSerializer.Deserialize<ChampionRelationsData>((string)(await command.ExecuteScalarAsync(token))!,
            JsonOptions)!;
        Assert.Equal(5, result.Games);
        Assert.Equal(4, result.Wins);
        Assert.Equal(2, result.DirectObservations);
        var rival = Assert.Single(result.Rivals);
        Assert.Equal(22, rival.ChampionId);
        Assert.Equal(2, rival.Games);
        Assert.Equal(1, rival.Wins);
        var ally = Assert.Single(result.Allies);
        Assert.Equal(99, ally.ChampionId);
        Assert.Equal(3, ally.Games);
        Assert.Equal(2, ally.Wins);
        Assert.Equal(5, ally.BaselineGames);
        Assert.Equal(2, ally.BaselineWins);
    }

    private const string Fixtures = """
        fixture_matches AS (
          SELECT id AS match_id,jsonb_build_object('patch',patch,'queueId',queue) AS snapshot,
            region AS platform_region,synthetic AS is_synthetic,complete AS detail_complete,
            CASE WHEN expired THEN now()-interval '1 day' END AS expires_at
          FROM (VALUES ('valid','16.24',420,'la1'),('valid2','16.24',420,'la1'),('unpaired','16.24',420,'la1'),
            ('ally-baseline','16.24',420,'la1'),('ambiguous','16.24',420,'la1'),('oneway','16.24',420,'la1'),
            ('wrong-role','16.24',420,'la1'),
            ('patch','16.23',420,'la1'),('queue','16.24',440,'la1'),('region','16.24',420,'la2'),
            ('synthetic','16.24',420,'la1'),('incomplete','16.24',420,'la1'),('expired','16.24',420,'la1'))
            raw(id,patch,queue,region)
          CROSS JOIN LATERAL (SELECT raw.id='synthetic' AS synthetic,
            raw.id<>'incomplete' AS complete,raw.id='expired' AS expired) flags
        ),
        fixture_participants(match_id,participant_id,team_id,champion_id,role,won,lane_opponent_participant_id) AS (VALUES
          ('valid',1,100,804,'ADC',true,6),('valid',6,200,22,'BOTTOM',false,1),
          ('valid',2,100,99,'SUPPORT',true,NULL),('valid',7,200,40,'UTILITY',false,NULL),
          ('valid2',11,100,804,'BOTTOM',false,16),('valid2',16,200,22,'ADC',true,11),
          ('valid2',12,100,99,'UTILITY',false,NULL),('valid2',17,200,40,'SUPPORT',true,NULL),
          ('unpaired',21,100,804,'BOTTOM',true,NULL),('unpaired',26,200,22,'BOTTOM',false,NULL),
          ('unpaired',22,100,99,'SUPPORT',true,NULL),('unpaired',27,200,40,'UTILITY',false,NULL),
          ('ally-baseline',31,100,88,'BOTTOM',false,NULL),('ally-baseline',32,100,99,'UTILITY',false,NULL),
          ('ambiguous',1,100,804,'BOTTOM',true,6),('ambiguous',3,100,81,'BOT',true,8),
          ('ambiguous',6,200,22,'BOTTOM',false,1),('ambiguous',8,200,17,'ADC',false,3),
          ('oneway',1,100,804,'BOTTOM',true,6),('oneway',6,200,22,'BOTTOM',false,NULL),
          ('oneway',7,200,99,'UTILITY',false,NULL),
          ('wrong-role',41,100,804,'BOTTOM',true,46),('wrong-role',46,200,22,'MIDDLE',false,41),
          ('patch',1,100,804,'BOTTOM',false,NULL),('queue',1,100,804,'BOTTOM',false,NULL),
          ('region',1,100,804,'BOTTOM',false,NULL),
          ('synthetic',1,100,804,'BOTTOM',true,6),('synthetic',6,200,22,'BOTTOM',false,1),
          ('incomplete',1,100,804,'BOTTOM',true,6),('incomplete',6,200,22,'BOTTOM',false,1),
          ('expired',1,100,804,'BOTTOM',true,6),('expired',6,200,22,'BOTTOM',false,1)),
        """;
}
