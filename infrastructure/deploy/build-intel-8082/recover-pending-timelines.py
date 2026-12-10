#!/usr/bin/env python3
"""Run manually ONLY after a successful Timeline probe inside API 8082.
Rearm existing incomplete real matches, preserving spool volume and stored detail.
Does not perform a backfill or retry HTTP authorization errors.
"""
import subprocess, json, re, datetime
api='echo-task113-sandbox-api-1'
pg='build-intel-postgres-8082-postgres-1'
base=['docker','exec','--user','postgres',pg,'psql','-X','-At','-v','ON_ERROR_STOP=1','-U','build_intel_owner','-d','improved_train','-c']
ids=subprocess.check_output(base+["SELECT match_id FROM build_intelligence.matches WHERE NOT timeline_complete AND NOT is_synthetic AND match_id NOT LIKE 'QA-%' AND expires_at>now() ORDER BY captured_at LIMIT 100"],text=True).splitlines()
if any(not re.fullmatch(r'[A-Z0-9]+_[0-9]+',i) for i in ids):raise SystemExit('Unexpected match identity format')
paths=subprocess.check_output(['docker','exec',api,'find','/var/lib/build-intel/queue','-maxdepth','1','-name','*.json'],text=True).splitlines()
jobs=[]
for path in paths:
 job=json.loads(subprocess.check_output(['docker','exec',api,'cat',path]))
 if job.get('Snapshot',{}).get('MatchId') in ids:
  job['Attempts']=0;job['NextAttemptAt']=datetime.datetime.now(datetime.timezone.utc).isoformat()
  jobs.append((path,job))
image=subprocess.check_output(['docker','inspect','--format','{{.Config.Image}}',api],text=True).strip()
subprocess.run(['docker','stop',api],check=True,stdout=subprocess.DEVNULL)
try:
 for path,job in jobs:
  target='/spool/queue/'+path.rsplit('/',1)[1]
  subprocess.run(['docker','run','--rm','-i','--network','none','--user','1654:1654','--entrypoint','sh','-v','echo-task113-build-intel-queue:/spool',image,'-c','umask 077; cat > "$1.tmp" && mv "$1.tmp" "$1"','sh',target],input=json.dumps(job).encode(),check=True)
 if ids:
  sql="UPDATE build_intelligence.capture_jobs SET state='queued',attempts=0,updated_at=now() WHERE match_id IN ("+','.join("'"+i+"'" for i in ids)+")"
  subprocess.run(base+[sql],check=True,stdout=subprocess.DEVNULL)
finally:
 subprocess.run(['docker','start',api],check=True,stdout=subprocess.DEVNULL)
# Missing spool entries are recovered through existing detail dispatch, without historical download.
present={j['Snapshot']['MatchId'] for _,j in jobs}
import time
time.sleep(3)
for match in ids:
 if match not in present:
  subprocess.run(['docker','exec',api,'wget','-qO','/dev/null','http://127.0.0.1:8080/api/v1/matches/'+match],check=True,stdout=subprocess.DEVNULL)
print('target_matches='+str(len(ids))+' durable_jobs_rearmed='+str(len(jobs)))
