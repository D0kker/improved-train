#!/usr/bin/env python3
"""Import evaluated public Data Dragon recipe fields for patches already stored.
No Riot API key, no user data or full response is retained. Missing versions stay unknown.
"""
import json, subprocess, urllib.request, re, sys
container='build-intel-postgres-8082-postgres-1'
database=sys.argv[1] if len(sys.argv)>1 else 'improved_train'
if database not in ('improved_train','improved_train_test'): raise SystemExit('Unsupported database')
cmd=['docker','exec','-i','--user','postgres',container,'psql','-X','-At','-v','ON_ERROR_STOP=1','-U','build_intel_owner','-d',database]
def query(sql): return subprocess.check_output(cmd,input=sql,text=True).strip()
def get(url):
 with urllib.request.urlopen(url,timeout=30) as r:return json.load(r)
patches=query("SELECT DISTINCT snapshot->>'patch' FROM build_intelligence.matches WHERE snapshot->>'patch' IS NOT NULL;").splitlines()
versions=get('https://ddragon.leagueoflegends.com/api/versions.json')
def literal(value): return "'"+str(value).replace("'","''")+"'"
for patch in patches:
 if not re.fullmatch(r'\d+\.\d+',patch):continue
 version=next((v for v in versions if v.startswith(patch+'.')),None)
 if not version:print('catalog_version_unavailable patch='+patch);continue
 data=get('https://ddragon.leagueoflegends.com/cdn/'+version+'/data/en_US/item.json')['data']
 rows=[]
 for item_id,item in data.items():
  if not item_id.isdigit():continue
  components=[int(i) for i in item.get('from',[]) if str(i).isdigit()]
  upgrades=[int(i) for i in item.get('into',[]) if str(i).isdigit()]
  kind='consumable' if item.get('consumed') or item.get('consumeOnFull') else 'trinket' if 'Trinket' in item.get('tags',[]) else 'component_or_upgradeable' if upgrades else 'terminal_recipe_item' if components else 'standalone'
  rows.append('('+','.join([literal(patch),item_id,literal(version),literal(item.get('name','')),literal(json.dumps(components))+'::jsonb',literal(json.dumps(upgrades))+'::jsonb',literal(kind)])+')')
 query('INSERT INTO build_intelligence.item_catalog VALUES '+','.join(rows)+' ON CONFLICT(patch,item_id) DO UPDATE SET data_version=excluded.data_version,item_name=excluded.item_name,component_ids=excluded.component_ids,upgrade_ids=excluded.upgrade_ids,item_kind=excluded.item_kind;')
 print('catalog_patch='+patch+' version='+version+' items='+str(len(rows)))
