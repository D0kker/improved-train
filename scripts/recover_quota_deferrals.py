#!/usr/bin/env python3
"""Recover the legacy quota deferral signature in an OFFLINE copy of the spool.

Stop the owning API before copying files back. Never use against a live spool.
Does not change snapshots, attempts, capacity, retention or authorization parks.
"""
import argparse
from datetime import datetime, timedelta, timezone
import json
import os
from pathlib import Path


def is_quota_deferral(job, now, retention_days):
    try:
        created = datetime.fromisoformat(job['CreatedAt'].replace('Z', '+00:00'))
        retry = datetime.fromisoformat(job['NextAttemptAt'].replace('Z', '+00:00'))
        return (
            job['Attempts'] == 0
            and created.tzinfo is not None and retry.tzinfo is not None
            and retry.utcoffset() == timedelta(0)
            and (retry.hour, retry.minute, retry.second, retry.microsecond) == (0, 0, 1, 0)
            and created < now < retry
            and created + timedelta(days=retention_days) > now
        )
    except (KeyError, TypeError, ValueError):
        return False


def recover(directory, retention_days, apply=False):
    now = datetime.now(timezone.utc)
    count = 0
    for path in sorted(directory.glob('*.json')):
        try:
            job = json.loads(path.read_text())
        except (ValueError, UnicodeError):
            continue
        if not is_quota_deferral(job, now, retention_days):
            continue
        count += 1
        if apply:
            job['NextAttemptAt'] = now.isoformat()
            temporary = path.with_suffix('.tmp')
            with open(temporary, 'w', opener=lambda name, flags: os.open(name, flags, 0o600)) as stream:
                json.dump(job, stream)
                stream.flush()
                os.fsync(stream.fileno())
            temporary.replace(path)
    return count


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--offline-spool', required=True, type=Path)
    parser.add_argument('--retention-days', required=True, type=int)
    parser.add_argument('--apply', action='store_true')
    args = parser.parse_args()
    if not 1 <= args.retention_days <= 30 or not args.offline_spool.is_dir():
        parser.error('An existing offline spool and the active retention (1–30 days) are required')
    print(json.dumps({'quotaDeferrals': recover(args.offline_spool, args.retention_days, args.apply), 'applied': args.apply}))
