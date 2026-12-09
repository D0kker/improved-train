#!/usr/bin/env bash
set -euo pipefail
umask 077

repo_root=$(cd -- "$(dirname -- "$0")/.." && pwd -P)
temp_root=$(mktemp -d /tmp/improved-train-pki-test.XXXXXXXX)
chmod 0700 "$temp_root"
test_container="improved-train-pki-test-${temp_root##*.}"
cleanup() {
    docker rm -f "$test_container" >/dev/null 2>&1 || true
    rm -rf -- "$temp_root"
}
trap cleanup EXIT HUP INT TERM

password_file="$temp_root/test-only-passphrase"
openssl rand -hex 32 > "$password_file"
chmod 0600 "$password_file"
source_root="$temp_root/source"
restore_root="$temp_root/restore"
export PKI_UID=$(id -u)
export PKI_GID=$(id -g)

PKI_ROOT="$source_root" "$repo_root/scripts/pki.sh" init
PKI_ROOT="$source_root" PKI_TEST_MODE=true \
  docker compose --project-directory "$repo_root" -f "$repo_root/docker-compose.pki.yml" run \
    --rm --name "$test_container" --no-deps \
    --volume "$password_file:/run/pki-test-password:ro" \
    --env PKI_TEST_MODE=true pki selftest > "$temp_root/selftest.log" 2>&1 || {
      tail -n 80 "$temp_root/selftest.log" >&2
      exit 1
    }
rg 'PKI_SELFTEST=PASS' "$temp_root/selftest.log"

archive_path=$(find "$source_root/backups" -maxdepth 1 -type f -name '*.tar.gz.enc' -print -quit)
[[ -n $archive_path ]]
archive_name=${archive_path##*/}
backup_id=${archive_name%.tar.gz.enc}

PKI_ROOT="$restore_root" "$repo_root/scripts/pki.sh" init
cp -- "$source_root/backups/$archive_name" "$restore_root/backups/"
cp -- "$source_root/backups/$archive_name.sig" "$restore_root/backups/"
cp -- "$source_root/backups/$archive_name.ca.crt" "$restore_root/backups/"
chmod 0600 "$restore_root/backups/"*

PKI_ROOT="$restore_root" PKI_TEST_MODE=true \
  docker compose --project-directory "$repo_root" -f "$repo_root/docker-compose.pki.yml" run \
    --rm --name "$test_container" --no-deps \
    --volume "$password_file:/run/pki-test-password:ro" \
    --env PKI_TEST_MODE=true pki restore "$backup_id" > "$temp_root/restore.log" 2>&1 || {
      tail -n 80 "$temp_root/restore.log" >&2
      exit 1
    }

cmp -s "$source_root/ca/ca.crt" "$restore_root/ca/ca.crt"
grep -q 'BEGIN ENCRYPTED PRIVATE KEY' "$restore_root/ca/private/ca.key"
openssl crl -in "$restore_root/crl/ca.crl" -CAfile "$restore_root/ca/ca.crt" -verify -noout >/dev/null
openssl verify -crl_check -CRLfile "$restore_root/crl/ca.crl" \
  -CAfile "$restore_root/ca/ca.crt" "$restore_root/issued/selftest-leaf.crt" \
  >"$temp_root/revoked-check.log" 2>&1 && {
    printf 'El certificado revocado quedó válido tras restore.\n' >&2
    exit 1
}
printf 'PKI_DOCKER_LIFECYCLE=PASS; identidad no-root, red none, FS read-only + mounts autorizados, init/firma/verify/renovación de cliente/expiry/CRL/revoke/backup/restore.\n'
