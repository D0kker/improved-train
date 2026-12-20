"""Production SQL against VALUES only; no DDL or persisted fixtures."""
import json
import pathlib
import subprocess
import sys
root=pathlib.Path(__file__).resolve().parents[2]
def literal(value):
    if value is None:return 'NULL'
    if isinstance(value,bool):return 'true' if value else 'false'
    if isinstance(value,int):return str(value)
    return "'"+str(value).replace("'","''")+"'"
def values(rows):return ',\n'.join('('+','.join(literal(v) for v in row)+')' for row in rows)
rune={'primaryStyle':'8000','secondaryStyle':'8100','keystone':8005,'selections':[8005,9111],'statShards':[5008,5001],'detailedSelections':[{'perk':8005,'var1':12}]}
reordered={**rune,'selections':[9111,8005],'detailedSelections':[{'perk':8005,'var1':999}]}
matches=[]
for name in ['a','b','c','top','patch','region','queue','synthetic','expired','partial','QA-test']:
    matches.append([name,json.dumps({'patch':'16.23' if name=='patch' else '16.24','queueId':440 if name=='queue' else 400}), 'na1' if name=='region' else 'la1', name=='synthetic',name!='partial',name=='expired'])
participants=[
 ['a',1,100,1,'JUNGLE',True,6,json.dumps(rune),json.dumps([1001,1001,0,None,-1,9.5,'bad',2001]),'One'],
 ['a',6,200,2,'JUNGLE',False,1,None,'[]','Two'],
 ['b',1,100,1,'JUNGLE',False,6,json.dumps(reordered),'[1001,3001]','One'],
 ['b',6,200,2,'JUNGLE',True,1,None,'[]','Two'],
 ['c',1,100,1,'JUNGLE',False,3,None,None,'One'],
 ['c',3,100,3,'JUNGLE',False,1,None,'[]','Ally'],
 ['top',1,100,1,'TOP',True,None,None,'[1001]','One']]
for name in ['patch','region','queue','synthetic','expired','partial','QA-test']:
    participants.append([name,1,100,1,'JUNGLE',True,None,None,'[1001]','One'])
fixture='WITH match_values(match_id,raw,platform_region,is_synthetic,detail_complete,expired) AS (VALUES '+values(matches)+'''),
fixture_matches AS (SELECT match_id,raw::jsonb AS snapshot,platform_region,is_synthetic,detail_complete,true AS timeline_complete,CASE WHEN expired THEN now()-interval '1 day' ELSE NULL END AS expires_at FROM match_values),
participant_values(match_id,participant_id,team_id,champion_id,role,won,lane_opponent_participant_id,runes_raw,inventory_raw,champion_name) AS (VALUES '''+values(participants)+'''),
fixture_participants AS (SELECT match_id,participant_id,team_id,champion_id,role,won,lane_opponent_participant_id,runes_raw::jsonb AS runes,inventory_raw::jsonb AS inventory,jsonb_build_object('championName',champion_name) AS performance FROM participant_values),
catalog_values(patch,item_id,item_kind) AS (VALUES ('16.24',1001,'standalone'),('16.24',2001,'terminal_recipe_item'),('16.24',3001,'component_or_upgradeable')),
fixture_catalog AS (SELECT *, 'Synthetic item'::text AS item_name,'16.24.1'::text AS data_version,'[]'::jsonb AS component_ids FROM catalog_values),
fixture_events AS (SELECT NULL::text AS match_id,0::integer AS participant_id,0::bigint AS event_id,0::bigint AS timestamp_ms,''::text AS event_type,NULL::integer AS item_id,NULL::integer AS before_item_id,NULL::integer AS after_item_id,'{}'::jsonb AS details WHERE false),
fixture_frames AS (SELECT NULL::text AS match_id,0::integer AS participant_id,0::bigint AS timestamp_ms WHERE false),
'''
prefix_parts=(root/'apps/api/src/LolAnalyzer.Infrastructure/Champions/ChampionObservationSql.cs').read_text().split('"""')
context_prefix=prefix_parts[1]
prefix=context_prefix+prefix_parts[3]
container=sys.argv[1] if len(sys.argv)>1 else 'build-intel-postgres-8082-postgres-1'
def query(source,role='JUNGLE',champion=1,patch="'16.24'",queue='400',region="'la1'",corpus=fixture):
    suffix=(root/f'apps/api/src/LolAnalyzer.Infrastructure/Champions/{source}.cs').read_text().split('"""')[1]
    sql=((context_prefix if source=='PostgreSqlChampionRelationsDataSource' else prefix)+suffix).replace('WITH contexts',corpus+'contexts',1).replace('build_intelligence.matches','fixture_matches').replace('build_intelligence.participants','fixture_participants').replace('build_intelligence.item_catalog','fixture_catalog').replace('build_intelligence.timeline_events','fixture_events').replace('build_intelligence.participant_frames','fixture_frames')
    for key,val in [('minimum_build_samples','3'),('window','120000'),('champion',str(champion)),('role',literal(role)),('patch',patch),('queue',queue),('region',region)]:sql=sql.replace('@'+key,val)
    result=subprocess.run(['docker','exec','-i',container,'sh','-c','psql -X -v ON_ERROR_STOP=1 -U "${POSTGRES_USER:-postgres}" -d "$POSTGRES_DB" -tA'],input='BEGIN READ ONLY;\n'+sql+';\nROLLBACK;',text=True,capture_output=True)
    if result.returncode:raise RuntimeError(result.stderr)
    return json.loads(next(line for line in result.stdout.splitlines() if line.startswith('{')))
source='PostgreSqlChampionInsightsDataSource'
r=query(source)
assert (r['games'],r['wins'],r['distinctMatches'])==(3,1,3)
assert r['runeObservations']==2 and len(r['runes'])==1
assert (r['runes'][0]['games'],r['runes'][0]['wins'])==(2,1)
assert r['itemObservations']==2
items={x['itemId']:x for x in r['items']}
assert set(items)=={1001,2001,3001} and (items[1001]['games'],items[1001]['wins'])==(2,1)
assert items[2001]['kind']=='completed' and items[3001]['kind']=='component'
assert r['matchupObservations']==2 and len(r['matchups'])==1
assert (r['matchups'][0]['championId'],r['matchups'][0]['games'],r['matchups'][0]['wins'])==(2,2,1)
tier=query('PostgreSqlTierListDataSource')
entry=next(x for x in tier['entries'] if x['championId']==1)
assert (entry['games'],entry['wins'])==(r['games'],r['wins'])
assert query(source,role='TOP')['games']==1
assert query(source,role='UTILITY')['games']==0
assert query(source,champion=999)['runes']==[]
assert query(source,region='NULL')['games']==4
assert query(source,queue='440')['games']==1
assert query(source,patch="'16.23'")['games']==1
print('PASS: shared context/quality, champion-role summary parity, normalized runes ignoring result metadata, inventory deduplication, no invalid items, actual opposite-team lane opponent, empty/partial data, patch/region/queue isolation.')

changed={**reordered,'keystone':8008,'selections':[8008,9111]}
assert len(query(source,corpus=fixture.replace(literal(json.dumps(reordered)),literal(json.dumps(changed))))['runes'])==2
changed={**reordered,'statShards':[5001,5008]}
assert len(query(source,corpus=fixture.replace(literal(json.dumps(reordered)),literal(json.dumps(changed))))['runes'])==2
changed={**reordered,'selections':[8005,'invalid']}
assert query(source,corpus=fixture.replace(literal(json.dumps(reordered)),literal(json.dumps(changed))))['runeObservations']==1
assert query(source,corpus=fixture.replace("('b',6,200,2,'JUNGLE'","('b',6,200,2,'TOP'"))['matchupObservations']==1
print('PASS: distinct keystones/stat-shard positions do not merge, malformed selections are uncovered, cross-role opponents are excluded.')

relations=query('PostgreSqlChampionRelationsDataSource')
assert (relations['games'],relations['wins'],relations['directObservations'])==(2,1,2)
assert len(relations['rivals'])==1
assert (relations['rivals'][0]['championId'],relations['rivals'][0]['games'],relations['rivals'][0]['wins'])==(2,2,1)
assert relations['allies']==[]
assert 'puuid' not in json.dumps(relations).lower()
print('PASS: relations retain the selected context, require reciprocal opposing direct lanes, exclude ambiguous roles and emit only aggregate champions.')
