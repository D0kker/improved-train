#!/usr/bin/env python3
import argparse
import json
import random
import re
import os
import hashlib
import time
from pathlib import Path
from urllib.parse import quote, urlencode
from urllib.request import urlopen, Request
from urllib.error import HTTPError, URLError

p = argparse.ArgumentParser()
p.add_argument('--seed-match')
p.add_argument('--replay-file', type=Path, help='Private JSON list of checkpoint queries to retry before discovery')
p.add_argument('--base-url', default='http://127.0.0.1:8082')
p.add_argument('--platform', default='la1')
p.add_argument('--target', type=int, default=1000)
p.add_argument('--delay', type=int, default=45)
p.add_argument('--state', type=Path, default=Path('.match-seeder-state.json'))
a = p.parse_args()
if a.delay < 45 or a.target < 1:
    p.error('delay >= 45 and target >= 1 required')

def get(path, **params):
    url = a.base_url.rstrip('/') + path + '?' + urlencode({'platformRegion': a.platform, **params})
    for attempt in range(4):
        try:
            with urlopen(Request(url, headers={'Accept':'application/json'}), timeout=200) as response:
                return json.load(response)
        except HTTPError as e:
            if e.code not in (429, 500, 502, 503, 504) or attempt == 3:
                raise
            try: retry = int(e.headers.get('Retry-After', '0'))
            except ValueError: retry = 0
            time.sleep(max(a.delay, retry, 2 ** attempt))
        except (URLError, TimeoutError):
            if attempt == 3: raise
            time.sleep(a.delay)

def match_id(item):
    if isinstance(item, str): return item
    return item.get('matchId') or item.get('riotMatchId') or item.get('id')

def save():
    tmp = a.state.with_suffix('.tmp')
    with open(tmp, 'w', opener=lambda path, flags: os.open(path, flags, 0o600)) as stream:
        json.dump(state, stream, indent=2)
        stream.flush()
        os.fsync(stream.fileno())
    tmp.replace(a.state)

if a.state.exists():
    state = json.loads(a.state.read_text())
    if state['platform'] != a.platform or state['base'] != a.base_url:
        p.error('Checkpoint belongs to another environment')
else:
    if not a.seed_match: p.error('--seed-match required for first run')
    state = {'current':a.seed_match, 'seen':[], 'pool':[], 'platform':a.platform, 'base':a.base_url}
    save()
seen = set(state['seen'])
if a.replay_file:
    replay = json.loads(a.replay_file.read_text())
    if not isinstance(replay, list) or any(not isinstance(mid, str) or not re.fullmatch(re.escape(a.platform.upper()) + r'_\d+', mid) or mid not in seen for mid in replay):
        p.error('Replay requires previously queried Match IDs from this checkpoint and platform')
    batch = hashlib.sha256(json.dumps(replay).encode()).hexdigest()
    if state.get('replayBatch') != batch:
        state['replay'] = list(dict.fromkeys(state.get('replay', []) + replay))
        state['replayBatch'] = batch
        save()

try:
    while len(seen) < a.target or state.get('replay'):
        if state.get('replay'):
            replay_id = state['replay'][0]
            detail = get('/api/v1/matches/' + quote(replay_id, safe=''))
            replay_players = {x['puuid'] for team in detail['teams'] for x in team['participants'] if x.get('puuid')}
            if len(replay_players) != 10:
                raise ValueError('Expected ten participants for replay')
            state['replay'].pop(0)
            save()
            print(f'Replay capture requested; {len(state["replay"])} remaining (persistence is asynchronous)', flush=True)
            time.sleep(a.delay)
            continue
        current = state['current']
        if current not in seen:
            detail = get('/api/v1/matches/' + quote(current, safe=''))
            players = list(dict.fromkeys(x['puuid'] for x in [x for team in detail['teams'] for x in team['participants']] if x.get('puuid')))
            if len(players) != 10: raise ValueError('Expected ten participants')
            state['pool'] = list(dict.fromkeys(state['pool'] + players))
            state['players'] = players
            seen.add(current)
            state['seen'].append(current)
            save()
            print(f'[{len(seen)}/{a.target}] {current}: capture requested', flush=True)
            if len(seen) >= a.target: break
            print(f'Waiting {a.delay}s...', flush=True)
            time.sleep(a.delay)
        candidates = state['players'].copy()
        random.shuffle(candidates)
        fallback = [x for x in state['pool'] if x not in candidates]
        random.shuffle(fallback)
        next_id = None
        for player in candidates + fallback[:10]:
            history = get('/api/v1/players/' + quote(player, safe='') + '/recent-matches', start=0, count=5)
            items = history if isinstance(history, list) else history['matches']

            if isinstance(items, dict):
                for key in ('items', 'matches', 'results'):
                    if isinstance(items.get(key), list):
                        items = items[key]
                        break
                else:
                    raise ValueError(
                        f'Unknown history structure: {list(items.keys())}'
                    )

            if not isinstance(items, list):
                raise ValueError('Expected match history list')
            ids = [mid for item in items[:5] if (mid := match_id(item)) and mid not in seen]
            if ids:
                next_id = random.choice(ids)
                break
            time.sleep(a.delay)
        if not next_id:
            print('No unseen match found. Stop; checkpoint retained.', flush=True)
            break
        state['current'] = next_id
        save()
except KeyboardInterrupt:
    print('\nStopped. Checkpoint retained.', flush=True)
except (HTTPError, URLError, TimeoutError, KeyError, ValueError, TypeError) as e:
    raise SystemExit(f'Stopped: {type(e).__name__}: {e}')

