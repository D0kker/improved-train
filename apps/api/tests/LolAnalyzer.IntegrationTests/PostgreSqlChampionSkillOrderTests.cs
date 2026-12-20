using System.Text.Json;
using LolAnalyzer.Application.Champions;
using LolAnalyzer.Infrastructure.Champions;
using Npgsql;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

// All database relations are shadowed by VALUES CTEs. The transaction is read
// only, and no real match/player rows or persistence schema are read or written.
public sealed class PostgreSqlChampionSkillOrderTests
{
    public static bool IsPostgresEnabled => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_CONNECTION"));
    private static readonly string[] Abilities = ["Q", "W", "E", "R"];
    private static readonly int[] Standard = [1, 3, 2, 1, 1, 4, 1, 3, 1, 3, 4, 3, 3, 2, 2, 4, 2, 2];
    private static readonly int[] Alternative = [3, 1, 2, 3, 3, 4, 3, 1, 3, 1, 4, 1, 1, 2, 2, 4, 2, 2];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact(Skip = "Opt-in isolated PostgreSQL only.", SkipUnless = nameof(IsPostgresEnabled))]
    public async Task ProductionSqlKeepsContextParticipantIdentitySourceOrderAndCoherentDenominators()
    {
        var data = await ReadAsync(99, "MIDDLE");
        Assert.Equal(6, data.Games);
        Assert.Equal(5, data.DistinctMatches);
        Assert.Equal(11, data.EligibleMatches);
        var general = ChampionInsightsStatistics.Calculate(data, DateTimeOffset.UtcNow);
        Assert.Equal(60, general.RoleRate);
        Assert.Equal(100d * 5 / 11, general.PickRate);
        Assert.Equal(9d, data.AverageKda);
        Assert.Equal(1400, data.MedianDurationSeconds);
        Assert.Equal(6, data.ValidSpellObservations);
        Assert.Equal(2, data.SummonerSpells.Count);
        Assert.Equal((4, 6, 5), (data.SummonerSpells[0].FirstSpellId, data.SummonerSpells[0].SecondSpellId, data.SummonerSpells[0].Games));
        Assert.Equal((4, 7, 1), (data.SummonerSpells[1].FirstSpellId, data.SummonerSpells[1].SecondSpellId, data.SummonerSpells[1].Games));
        Assert.Equal(6, data.SkillOrder!.Observations.Count);
        // The copied source event is retained by SQL, then deduplicated by the
        // engine. Joining two selected participants in one match cannot multiply it.
        Assert.Single(data.SkillOrder.Observations, observation => observation.Events.Count == 19);
        Assert.Equal(4, data.SkillOrder.Observations.Count(observation => observation.FinalLevel == 18 && observation.TimelineComplete));
        var sameTimestamp = data.SkillOrder.Observations.First(observation => observation.Events.Count == 19).Events.Take(4).ToArray();
        Assert.All(sameTimestamp, observation => Assert.Equal(100, observation.TimestampMilliseconds));
        Assert.Equal(sameTimestamp.OrderBy(observation => observation.SourceOrder).ThenBy(observation => observation.EventId), sameTimestamp);
        var result = ChampionInsightsStatistics.Calculate(data, DateTimeOffset.UtcNow).SkillOrder;
        Assert.Equal("available", result.Status);
        Assert.True(result.IsComplete);
        Assert.Equal(18, result.Sequence.Count);
        Assert.Equal(["Q", "E", "W"], result.Priority);
        Assert.Equal(Standard.Select(slot => Abilities[slot - 1]), result.Sequence.Select(step => step.Ability));
        Assert.Equal(4, result.EligibleObservations);
        Assert.Equal(3, result.Observations);
        Assert.Equal(2, result.Wins);
        Assert.Equal(100d * 2 / 3, result.WinRate);
        Assert.Equal(75, result.PickRate);
        Assert.Equal(new SkillOrderCoverage(6, 5, 5, 4, 1), result.Coverage);
        Assert.All(result.Sequence, step => Assert.Null(step.ChampionLevel));
    }

    [Fact(Skip = "Opt-in isolated PostgreSQL only.", SkipUnless = nameof(IsPostgresEnabled))]
    public async Task PartialGamesUseObservedPrefixAndExcludeShorterGamesOnlyFromLongerHorizons()
    {
        var data = await ReadAsync(99, "UTILITY");
        Assert.Equal(3, data.Games);
        var result = ChampionInsightsStatistics.Calculate(data, DateTimeOffset.UtcNow).SkillOrder;
        Assert.Equal("partial", result.Status);
        Assert.False(result.IsComplete);
        Assert.Equal("learningPosition", result.Axis);
        Assert.Equal("observedPrefix", result.Selection);
        Assert.Equal(3, result.PrefixLength);
        Assert.Equal(["Q", "E", "W"], result.Sequence.Select(step => step.Ability));
        Assert.Empty(result.Priority);
        Assert.Equal(3, result.EligibleObservations);
        Assert.Equal(2, result.Observations);
        Assert.Equal(1, result.Wins);
        Assert.Equal(50, result.WinRate);
        Assert.Equal(100d * 2 / 3, result.PickRate);
        Assert.Equal(new SkillOrderCoverage(3, 3, 3, 0, 0), result.Coverage);
    }

    [Theory(Skip = "Opt-in isolated PostgreSQL only.", SkipUnless = nameof(IsPostgresEnabled))]
    [InlineData(126, 2)]
    [InlineData(99999, 0)]
    public async Task UnsupportedMechanicsAndMissingChampionDoNotFabricateSequences(int champion, int expectedGames)
    {
        var data = await ReadAsync(champion, "MIDDLE");
        Assert.Equal(expectedGames, data.Games);
        var result = ChampionInsightsStatistics.Calculate(data, DateTimeOffset.UtcNow).SkillOrder;
        Assert.Equal("insufficient_data", result.Status);
        Assert.Empty(result.Sequence);
        Assert.Null(result.WinRate);
        Assert.Null(result.PickRate);
    }

    private static async Task<ChampionInsightsData> ReadAsync(int champion, string role)
    {
        var builder = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_CONNECTION")!);
        if (builder.Database?.EndsWith("_test", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("PostgreSQL fixtures require an isolated database ending in _test.");
        var passwordFile = Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_PASSWORD_FILE");
        if (!string.IsNullOrWhiteSpace(passwordFile)) builder.Password = File.ReadAllText(passwordFile).Trim();
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        var token = TestContext.Current.CancellationToken;
        await connection.OpenAsync(token);
        await using var transaction = await connection.BeginTransactionAsync(token);
        await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", connection, transaction)) await readOnly.ExecuteNonQueryAsync(token);
        var sql = PostgreSqlChampionInsightsDataSource.Sql
            .Replace("build_intelligence.matches", "fixture_matches", StringComparison.Ordinal)
            .Replace("build_intelligence.participants", "fixture_participants", StringComparison.Ordinal)
            .Replace("build_intelligence.timeline_events", "fixture_events", StringComparison.Ordinal)
            .Replace("build_intelligence.participant_frames", "fixture_frames", StringComparison.Ordinal)
            .Replace("build_intelligence.item_catalog", "fixture_catalog", StringComparison.Ordinal);
        Assert.StartsWith("WITH contexts", sql, StringComparison.Ordinal);
        sql = "WITH " + FixtureRelations() + sql[5..];
        await using var command = new NpgsqlCommand(sql, connection, transaction) { CommandTimeout = 10 };
        command.Parameters.AddWithValue("champion", champion);
        command.Parameters.AddWithValue("role", role);
        command.Parameters.AddWithValue("patch", "16.24");
        command.Parameters.AddWithValue("queue", 420);
        command.Parameters.AddWithValue("region", "la1");
        command.Parameters.AddWithValue("window", 120000);
        command.Parameters.AddWithValue("minimum_build_samples", 3);
        var json = (string)(await command.ExecuteScalarAsync(token))!;
        await transaction.RollbackAsync(token);
        return JsonSerializer.Deserialize<ChampionInsightsData>(json, JsonOptions)!;
    }

    private static string FixtureRelations()
    {
        var matchNames = new[] { "a", "b", "c", "short", "none", "partial-a", "partial-b", "partial-c", "top", "patch", "region", "queue", "synthetic", "expired", "detail", "QA-filtered", "special-a", "special-b" };
        var matches = matchNames.Select(name => $"({Literal(name)},{Literal(JsonSerializer.Serialize(new { patch = name == "patch" ? "16.23" : "16.24", queueId = name == "queue" ? 440 : 420, durationSeconds = name switch { "a" => 1200, "b" => 1300, "c" => 1400, "short" => 1500, "none" => 1600, _ => 1500 } }))}::jsonb,{Literal(name == "region" ? "na1" : "la1")},{Bool(name == "synthetic")},{Bool(name != "detail")},{Bool(name != "none")},{(name == "expired" ? "now()-interval '1 day'" : "NULL::timestamptz")})");
        var participants = new List<string>();
        var events = new List<string>();
        foreach (var name in matchNames)
        {
            AddParticipant(name, 1);
            if (name == "a") AddParticipant(name, 2);
        }
        return """
            fixture_matches(match_id,snapshot,platform_region,is_synthetic,detail_complete,timeline_complete,expires_at) AS (VALUES
            """ + string.Join(",\n", matches) + "),\n" + """
            fixture_participants(match_id,participant_id,team_id,champion_id,role,won,lane_opponent_participant_id,runes,inventory,performance) AS (VALUES
            """ + string.Join(",\n", participants) + "),\n" + """
            fixture_events(match_id,event_id,timestamp_ms,participant_id,event_type,item_id,before_item_id,after_item_id,details) AS (VALUES
            """ + string.Join(",\n", events) + "),\n" + """
            fixture_frames AS (SELECT NULL::text AS match_id,0::integer AS participant_id,0::bigint AS timestamp_ms,'{}'::jsonb AS frame WHERE false),
            fixture_catalog AS (SELECT NULL::text AS patch,0::integer AS item_id,NULL::text AS item_kind,NULL::text AS item_name,NULL::text AS data_version,'[]'::jsonb AS component_ids WHERE false),
            """;

        void AddParticipant(string name, int participant)
        {
            var level = name switch { "short" or "partial-a" or "special-a" or "special-b" => 3, "partial-b" => 5, "partial-c" => 4, _ => 18 };
            var role = name.StartsWith("partial-", StringComparison.Ordinal) ? "UTILITY" : name == "top" ? "TOP" : "MIDDLE";
            var won = name is "a" or "b" or "short" or "partial-a" or "partial-c" && participant == 1;
            var champion = name.StartsWith("special-", StringComparison.Ordinal) ? 126 : 99;
            var performance = JsonSerializer.Serialize(new
            {
                championName = "Synthetic champion",
                kills = 3,
                deaths = 0,
                assists = 6,
                summonerSpell1Id = name == "a" && participant == 2 ? 6 : 4,
                summonerSpell2Id = name == "a" && participant == 2 ? 4 : name == "c" ? 7 : 6,
                performance = new { championLevel = level }
            });
            participants.Add($"({Literal(name)},{participant},100,{champion},{Literal(role)},{Bool(won)},NULL::integer,NULL::jsonb,'[]'::jsonb,{Literal(performance)}::jsonb)");
            if (name == "none") return;
            var sequence = name is "c" or "partial-c" ? Alternative : Standard;
            for (var i = 0; i < level; i++) AddEvent(i, 10000 + participant * 100 + (18 - i));
            if (name == "a" && participant == 1) AddEvent(0, 999999);

            void AddEvent(int i, long eventId)
            {
                var timestamp = i < 3 ? 100 : (i + 1) * 100;
                var sourceOrder = participant * 100 + i + 1;
                var details = JsonSerializer.Serialize(new { participantId = participant, skillSlot = sequence[i], levelUpType = "NORMAL", sourceOrder });
                events.Add($"({Literal(name)},{eventId}::bigint,{timestamp}::bigint,{participant},'SKILL_LEVEL_UP',NULL::integer,NULL::integer,NULL::integer,{Literal(details)}::jsonb)");
            }
        }
    }

    private static string Literal(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
    private static string Bool(bool value) => value ? "true" : "false";
}
