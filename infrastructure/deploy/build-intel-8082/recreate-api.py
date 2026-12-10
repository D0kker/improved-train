#!/usr/bin/env python3
"""Recreate only API 8082, carrying its active runtime Riot secret in memory."""
import os, subprocess, sys
from pathlib import Path
root = Path(__file__).resolve().parents[3]
key = subprocess.check_output(['docker','exec','echo-task113-sandbox-api-1','printenv','RIOT_API_KEY'],text=True).strip()
if not key: raise SystemExit('Missing active runtime Riot secret')
active_image = subprocess.check_output(['docker','inspect','--format','{{.Config.Image}}','echo-task113-sandbox-api-1'],text=True).strip()
env = os.environ.copy()
env.update(DEPLOY_RIOT_API_KEY=key,BUILD_INTEL_IMAGE=sys.argv[1] if len(sys.argv)>1 else active_image,BUILD_INTEL_SECRET_DIR='/run/user/1000/build-intel-postgres')
raise SystemExit(subprocess.run(['docker','compose','-f',str(root/'infrastructure/deploy/build-intel-8082/api.compose.yml'),'up','-d','--no-build','--no-deps','--force-recreate','--wait','api'],env=env,cwd=root).returncode)
