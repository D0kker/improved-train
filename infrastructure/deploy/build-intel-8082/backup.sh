#!/bin/sh
set -eu
umask 077
container=build-intel-postgres-8082-postgres-1
backup_dir=${BUILD_INTEL_BACKUP_DIR:-/data/backups/build-intel-8082}
mkdir -p "$backup_dir"
chmod 0700 "$backup_dir"
file="$backup_dir/improved_train-$(date -u +%Y%m%dT%H%M%SZ).dump"
docker exec --user postgres "$container" pg_dump -U build_intel_owner -Fc improved_train > "$file"
chmod 0600 "$file"
printf 'Backup created: %s\n' "$file"
