"""Exercise the exact equipment SQL using read-only VALUES, never persisted fixtures."""
import importlib.util
import json
import pathlib
import sys
spec = importlib.util.spec_from_file_location('insights_sql', pathlib.Path(__file__).with_name('verify-sql.py'))
sql = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sql)
values = sql.values
catalog = [(1001,'component_or_upgradeable',[]),(3006,'component_or_upgradeable',[1001]),(3047,'terminal_recipe_item',[1001]),
           (3031,'terminal_recipe_item',[1036]),(1036,'component_or_upgradeable',[]),(1055,'standalone',[]),
           (2003,'consumable',[]),(3340,'trinket',[]),(3363,'trinket',[]),(3364,'trinket',[])]
rows = [('one',True,True,'16.24',400,'la1',False,False,'JUNGLE'),('two',False,True,'16.24',400,'la1',False,False,'JUNGLE'),
        ('missing',True,False,'16.24',400,'la1',False,False,'JUNGLE'),('top',True,True,'16.24',400,'la1',False,False,'TOP'),
        ('patch',True,True,'16.23',400,'la1',False,False,'JUNGLE'),('queue',True,True,'16.24',420,'la1',False,False,'JUNGLE'),
        ('region',True,True,'16.24',400,'na1',False,False,'JUNGLE'),('synthetic',True,True,'16.24',400,'la1',True,False,'JUNGLE'),
        ('expired',True,True,'16.24',400,'la1',False,True,'JUNGLE'),('QA-sample',True,True,'16.24',400,'la1',False,False,'JUNGLE')]
matches = [[r[0],json.dumps({'patch':r[3],'queueId':r[4]}),r[5],r[6],r[7],r[2]] for r in rows]
participants = [[r[0],1,100,1,r[8],r[1],None,None,json.dumps([3031,3031,3006,3340,2003,0,0]) if r[0]!='missing' else 'null','Fixture'] for r in rows]
events=[]
def event(match, order, timestamp, kind, item, before=None, after=None, undone=None, partial=False):
    events.append([match,1,order,timestamp,kind,item,before,after,json.dumps({'isPartial':partial,'revertedBySourceOrder':undone})])
for name in ['one','two']:
    event(name,1,1000,'ITEM_PURCHASED',1055)
    event(name,2,1000,'ITEM_PURCHASED',2003)
    event(name,3,1000,'ITEM_PURCHASED',2003,undone=4 if name=='one' else None)
    if name=='one':event(name,4,2000,'ITEM_UNDO',None,2003,0)
    event(name,5,120001,'ITEM_PURCHASED',1036)
    event(name,6,300000,'ITEM_PURCHASED',3006)
    event(name,7,310000,'ITEM_PURCHASED',3006)
    event(name,8,400000,'ITEM_SOLD',3006)
    event(name,9,500000,'ITEM_PURCHASED',3047)
    event(name,10,510000,'ITEM_PURCHASED',3340)
    event(name,11,520000,'ITEM_PURCHASED',3364)
event('two',12,530000,'ITEM_TRANSFORM',3364,3363,3364)
event('missing',1,1000,'ITEM_PURCHASED',1055)
frames=[[r[0],1,t] for r in rows if r[0]!='missing' for t in [0,120000,180000]]
fixture='WITH match_values(match_id,raw,platform_region,is_synthetic,expired,timeline_complete) AS (VALUES '+values(matches)+'''),
fixture_matches AS (SELECT match_id,raw::jsonb AS snapshot,platform_region,is_synthetic,true AS detail_complete,timeline_complete,CASE WHEN expired THEN now()-interval '1 day' ELSE NULL END AS expires_at FROM match_values),
participant_values(match_id,participant_id,team_id,champion_id,role,won,lane_opponent_participant_id,runes_raw,inventory_raw,champion_name) AS (VALUES '''+values(participants)+'''),
fixture_participants AS (SELECT match_id,participant_id,team_id,champion_id,role,won,lane_opponent_participant_id::integer AS lane_opponent_participant_id,runes_raw::jsonb AS runes,inventory_raw::jsonb AS inventory,jsonb_build_object('championName',champion_name) AS performance FROM participant_values),
catalog_values(item_id,item_kind,components) AS (VALUES '''+values([[i,k,json.dumps(c)] for i,k,c in catalog])+'''),
fixture_catalog AS (SELECT '16.24'::text AS patch,item_id,item_kind,'Item '||item_id AS item_name,'16.24.1'::text AS data_version,components::jsonb AS component_ids FROM catalog_values),
event_values(match_id,participant_id,event_id,timestamp_ms,event_type,item_id,before_item_id,after_item_id,raw) AS (VALUES '''+values(events)+'''),
fixture_events AS (SELECT match_id,participant_id,event_id,timestamp_ms,event_type,item_id,before_item_id,after_item_id,raw::jsonb AS details FROM event_values),
fixture_frames(match_id,participant_id,timestamp_ms) AS (VALUES '''+values(frames)+'''),
'''
def query(**kwargs):return sql.query('PostgreSqlChampionInsightsDataSource',corpus=fixture,**kwargs)
r=query(); e=r['equipment']; assert r['games']==3
assert len(e['catalog'])==10 and e['startingWindowSeconds']==120
one=next(o for o in e['observations'] if o['won'] and o['timelineComplete'])
two=next(o for o in e['observations'] if not o['won'])
assert [x['itemId'] for x in one['initialEvents']]==[1055,2003,2003,None]
assert one['initialEvents'][-1]['beforeItemId']==2003 and one['initialEvents'][-1]['afterItemId']==0
assert one['purchasedItemIds'].count(3006)==1 and 3047 in one['purchasedItemIds']
assert set(one['observedItemIds']) >= {3340,3364}
assert 3363 in two['observedItemIds'], 'A verified replacement proves prior free-trinket usage'
assert one['hasInitialFrames'] and one['purchaseHistoryVerified']
assert len(one['purchaseEvents']) == 11 and one['purchaseEvents'][-1]['itemId'] == 3364
missing=next(o for o in e['observations'] if not o['timelineComplete']);assert not missing['hasInitialFrames'] and missing['inventory'] is None
assert len(query(role='TOP')['equipment']['observations'])==1
assert len(query(region='NULL')['equipment']['observations'])==4
assert query(patch="'16.23'")['equipment']['catalog']==[]
assert len(query(queue='420')['equipment']['observations'])==1
assert query(champion=999)['equipment']['observations']==[]
print('PASS equipment SQL: initial quantities/undo/window, changing boots and unique purchases, multi-trinket evidence, final duplicate slots, missing timeline, patch/queue/region/role and corpus quality.')
