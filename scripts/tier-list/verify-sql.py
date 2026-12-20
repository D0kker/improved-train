"""Run the production query against VALUES fixtures only (no DDL or live table reads)."""
import json
import pathlib
import subprocess
import sys

root = pathlib.Path(__file__).resolve().parents[2]
observation_parts = (root / 'apps/api/src/LolAnalyzer.Infrastructure/Champions/ChampionObservationSql.cs').read_text().split('"""')
sql = observation_parts[1] + observation_parts[3] + (root / 'apps/api/src/LolAnalyzer.Infrastructure/Champions/PostgreSqlTierListDataSource.cs').read_text().split('"""')[1]
fixtures = """WITH fixture_match_rows(match_id,snapshot,platform_region,expires_at,is_synthetic) AS (VALUES
 ('a','{"patch":"16.9","queueId":420}'::jsonb,'la1',NULL::timestamptz,false),
 ('b','{"patch":"16.10","queueId":420}'::jsonb,'la1',NULL::timestamptz,false),
 ('c','{"patch":"16.10","queueId":420}'::jsonb,'la1',NULL::timestamptz,false),
 ('d','{"patch":"16.10","queueId":440}'::jsonb,'la1',NULL::timestamptz,false),
 ('e','{"patch":"16.10","queueId":420}'::jsonb,'na1',NULL::timestamptz,false),
 ('f','{"patch":"16.10","queueId":420}'::jsonb,'la1',NULL::timestamptz,true),
 ('g','{"queueId":420}'::jsonb,'la1',NULL::timestamptz,false)),
 fixture_rows(match_id,champion_id,won,performance,role) AS (VALUES
 ('a',1,true,'{"championName":"Old patch"}'::jsonb,'TOP'),
 ('b',1,true,'{"championName":"One"}'::jsonb,'TOP'),
 ('b',2,false,'{"championName":"Two"}'::jsonb,'SUPPORT'),
 ('c',1,false,'{"championName":"One"}'::jsonb,'MID'),
 ('c',3,NULL,'{}'::jsonb,'TOP'),
 ('b',4,true,'{}'::jsonb,'JUNGLE'),
 ('b',5,true,'{}'::jsonb,'ADC'),
 ('b',6,false,'{}'::jsonb,'unrecognized'),
 ('d',1,true,'{}'::jsonb,'TOP'),('e',1,true,'{}'::jsonb,'TOP'),('f',1,true,'{}'::jsonb,'TOP'),('g',1,true,'{}'::jsonb,'TOP')),
 fixture_matches AS (SELECT *,true AS detail_complete FROM fixture_match_rows),
 fixture_participants AS (SELECT *,row_number() OVER()::int AS participant_id,100 AS team_id,NULL::int AS lane_opponent_participant_id,NULL::jsonb AS runes,NULL::jsonb AS inventory FROM fixture_rows),
"""
sql = sql.replace('WITH contexts', fixtures + 'contexts', 1).replace('build_intelligence.matches', 'fixture_matches').replace('build_intelligence.participants', 'fixture_participants')
container = sys.argv[1] if len(sys.argv) > 1 else 'build-intel-postgres-8082-postgres-1'

def run(role='ALL', patch='NULL', region="'la1'", queue='NULL', explain=False):
    statement = sql.replace('@role', "'"+role+"'").replace('@patch', patch).replace('@region', region).replace('@queue', queue)
    if explain:
        statement = 'EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT) ' + statement
    result = subprocess.run(['docker','exec','-i',container,'sh','-c','psql -X -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -tA'],input='BEGIN READ ONLY;\n'+statement+';\nROLLBACK;\n',text=True,capture_output=True,check=True)
    lines = result.stdout.splitlines()
    if explain: return '\n'.join(lines)
    return json.loads(next(line for line in lines if line.startswith('{')))

all_roles = run()
assert all_roles['patch'] == '16.10'
assert all_roles['queueId'] == 420
assert all_roles['distinctMatches'] == 2
one = [x for x in all_roles['entries'] if x['championId'] == 1]
assert {(x['games'],x['wins'],x['role']) for x in one} == {(1,1,'TOP'),(1,0,'MIDDLE')}
assert len(all_roles['entries']) == 6
assert run('TOP')['entries'][0]['wins'] == 1
assert sum(x['games'] for x in all_roles['entries']) == 6
assert run('UTILITY')['entries'][0]['championId'] == 2
assert run('MIDDLE')['entries'][0]['wins'] == 0
assert run('JUNGLE')['entries'][0]['championId'] == 4
assert run('BOTTOM')['entries'][0]['championId'] == 5
assert any(x['role']=='UNKNOWN' for x in all_roles['entries'])
assert run(region='NULL')['distinctMatches'] == 3
assert run(queue='440')['distinctMatches'] == 1
assert run(patch="'99.1'")['entries'] == []
assert run(patch="'unknown'")['distinctMatches'] == 1
print('PASS: SQL fixtures: numeric patch selection, role normalization, ALL champion-role separation, NULL outcomes, distinct matches, zero wins, region, queue, empty context, synthetic exclusion.')
