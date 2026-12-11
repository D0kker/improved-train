"""Independent Counter replay of a private raw SQL snapshot versus its API snapshot.

Usage: python3 script.py raw.json report.json. Inputs must stay outside Git.
"""
import json, math, sys
from collections import Counter, defaultdict
raw=json.load(open(sys.argv[1])); report=json.load(open(sys.argv[2])); data=raw['equipment']
catalog={x['itemId']:x for x in data['catalog']};boot={1001} if 1001 in catalog else set()
while True:
    expanded=boot|{i for i,c in catalog.items() if set(c['componentIds'])&boot}
    if expanded==boot:break
    boot=expanded
trinkets={i for i,c in catalog.items() if c['kind']=='trinket' and i in [3340,3363,3364]}
groups={k:defaultdict(lambda:[0,0]) for k in ['startingBuilds','boots','trinkets','finalItems']};eligible=Counter()
def add(section,key,won):
    groups[section][key][0]+=1;groups[section][key][1]+=won
for observation in data['observations']:
    inv=observation['inventory'];valid=isinstance(inv,list) and len(inv)==7 and all(i is None or type(i) is int and i>=0 and (i==0 or i in catalog) for i in inv)
    inv=set(i for i in inv if i) if valid else set()
    purchases=observation['timelineComplete'] and observation['purchaseHistoryVerified']
    if purchases and boot:
        eligible['boots']+=1
        for i in set(observation['purchasedItemIds'])& (boot-{1001}):add('boots',i,observation['won'])
    if (purchases or valid) and len(trinkets)==3:
        eligible['trinkets']+=1
        used=inv|(set(observation['observedItemIds']) if purchases else set())
        for i in used&trinkets:add('trinkets',i,observation['won'])
    if valid and boot:
        eligible['finalItems']+=1
        for i in inv-boot:
            if catalog[i]['kind']=='terminal_recipe_item':add('finalItems',i,observation['won'])
    if not observation['timelineComplete'] or not observation['hasInitialFrames']:continue
    state=Counter();good=True
    for event in sorted(observation['initialEvents'],key=lambda e:(e['timestampMilliseconds'],e['eventId'])):
        if not 0<=event['timestampMilliseconds']<=data['startingWindowSeconds']*1000:continue
        ids=[event.get(k) for k in ['itemId','beforeItemId','afterItemId'] if event.get(k) and event[k]>0]
        if any(i not in catalog for i in ids):good=False;break
        tr=[catalog[i]['kind']=='trinket' for i in ids]
        if any(tr):
            if not all(tr):good=False
            continue
        if event['isPartial']:good=False;break
        item=event['itemId'];before=event['beforeItemId'];after=event['afterItemId'];kind=event['eventType']
        removed=None;added=None
        if kind=='ITEM_PURCHASED':added=item
        elif kind in ['ITEM_SOLD','ITEM_DESTROYED']:removed=item
        elif kind=='ITEM_UNDO':removed=before or item;added=after
        elif kind in ['ITEM_TRANSFORM','ITEM_UPGRADE']:
            if not before:good=False;break
            removed=before;added=item
        if removed:
            if state[removed]<=0:good=False;break
            state[removed]-=1
        if added:
            if added<=0:good=False;break
            state[added]+=1
    key=','.join(f'{i}:{quantity}' for i,quantity in sorted(state.items()) if quantity>0)
    if good and key:eligible['startingBuilds']+=1;add('startingBuilds',key,observation['won'])
for i in trinkets:groups['trinkets'].setdefault(i,[0,0])
def lower(w,n):
    if not n:return 0
    z=1.959963984540054;p=w/n
    return 100*(p+z*z/(2*n)-z*math.sqrt(p*(1-p)/n+z*z/(4*n*n)))/(1+z*z/n)
for name,limit in [('startingBuilds',2),('boots',2),('trinkets',3),('finalItems',8)]:
    actual=report[name];coverage=actual['coverage'];assert eligible[name]==coverage['eligibleObservations'],(name,eligible[name],coverage)
    assert coverage['totalObservations']==raw['games'] and coverage['uncoveredObservations']==raw['games']-eligible[name]
    assert coverage['groups']==len(groups[name])
    ordered=sorted(groups[name],key=lambda i:(-groups[name][i][0],-lower(groups[name][i][1],groups[name][i][0]),-(groups[name][i][1]/groups[name][i][0] if groups[name][i][0] else 0),i))[:limit]
    assert [e.get('itemId',e.get('key')) for e in actual['entries']]==ordered,name
    for entry in actual['entries']:
        key=entry.get('itemId',entry.get('key'));games,wins=groups[name][key]
        assert (games,wins)==(entry['results']['games'],entry['results']['wins'])
        expected=100*games/eligible[name] if eligible[name] else 0
        assert abs(expected-entry['frequencyPercent'])<1e-9
        assert abs(lower(wins,games)-entry['results']['wilsonLower95'])<1e-9
    print('PASS SQL/API',name,coverage)
