#!/bin/sh
set -eu
if [ "$#" -ne 1 ] || [ ! -r "$1" ]; then echo 'Usage: restore.sh /secure/path/database.dump' >&2; exit 2; fi
container=build-intel-postgres-8082-postgres-1
docker exec -i --user postgres "$container" pg_restore --clean --if-exists --no-owner -U build_intel_owner -d improved_train < "$1"
