#!/bin/sh
set -eu
umask 077
container=build-intel-postgres-8082-postgres-1
backup_dir=${BUILD_INTEL_BACKUP_DIR:-/home/dokker/.local/state/build-intel-backups}
retention=${BUILD_INTEL_BACKUP_RETENTION_DAYS:-14}
case "$retention" in ''|*[!0-9]*) exit 2;; esac
[ "$retention" -ge 1 ]
mkdir -p "$backup_dir"
chmod 0700 "$backup_dir"
exec 9>"$backup_dir/.lock"
flock -n 9 || exit 0
file="$backup_dir/improved_train-$(date -u +%Y%m%dT%H%M%SZ).dump"
trap 'rm -f "$file.tmp"' EXIT
if docker exec --user postgres "$container" pg_dump -U build_intel_owner -Fc -Z 6 improved_train > "$file.tmp" &&
 docker exec -i --user postgres "$container" pg_restore --list < "$file.tmp" >/dev/null; then
 mv "$file.tmp" "$file"
 sha256sum "$file" > "$file.sha256"
 printf '%s success %s bytes=%s\n' "$(date -u +%FT%TZ)" "$file" "$(wc -c < "$file")" >> "$backup_dir/results.log"
 find "$backup_dir" -type f \( -name '*.dump' -o -name '*.sha256' \) -mtime +"$retention" -delete
else
 printf '%s failed\n' "$(date -u +%FT%TZ)" >> "$backup_dir/results.log"
 exit 1
fi
