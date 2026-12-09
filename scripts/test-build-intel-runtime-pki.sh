#!/usr/bin/env bash
set -euo pipefail
umask 077

cd "$(dirname -- "$0")/.."
temp_dir=$(mktemp -d /tmp/build-intel-pki.XXXXXXXX)
project="f4c-${temp_dir##*.}"
project=${project,,}
container="$project-api"
compose=(docker compose -p "$project" --env-file /dev/null -f docker-compose.build-intel.yml -f "$temp_dir/offline.yml")
container_started=false
cleanup() {
    if [[ $container_started == true ]]; then
        docker rm -f "$container" >/dev/null 2>&1 || true
    fi
    docker image rm "$project-api" >/dev/null 2>&1 || true
    rm -rf -- "$temp_dir"
}
trap cleanup EXIT
trap 'exit 1' HUP INT TERM

san_uri=spiffe://improved-train/dev/worker-1/build-runtime
openssl req -new -x509 -newkey rsa:2048 -noenc -sha256 -days 1 \
    -subj /CN=F4C-ephemeral-test-ca \
    -addext 'basicConstraints=critical,CA:TRUE,pathlen:0' \
    -addext 'keyUsage=critical,keyCertSign,cRLSign' \
    -keyout "$temp_dir/ca.key" -out "$temp_dir/ca.crt" 2>/dev/null
openssl req -new -newkey rsa:2048 -noenc -subj /CN=improved-train-builds-runtime-dev \
    -keyout "$temp_dir/workload.key" -out "$temp_dir/workload.csr" 2>/dev/null
cat > "$temp_dir/leaf.cnf" <<EXT
basicConstraints=critical,CA:FALSE
keyUsage=critical,digitalSignature
subjectAltName=URI:$san_uri
authorityKeyIdentifier=keyid:always
subjectKeyIdentifier=hash
EXT
openssl x509 -req -sha256 -days 1 -in "$temp_dir/workload.csr" \
    -CA "$temp_dir/ca.crt" -CAkey "$temp_dir/ca.key" \
    -extfile "$temp_dir/leaf.cnf" -out "$temp_dir/workload.crt" 2>/dev/null

arn_prefix=arn:aws:rolesanywhere:us-east-1:549509005555
prepare=(
    scripts/prepare-build-intel-runtime.sh "$temp_dir/runtime" "$temp_dir/ca.crt"
    "$temp_dir/workload.crt" "$temp_dir/workload.key" "$san_uri"
    "$arn_prefix:trust-anchor/00000000-0000-0000-0000-000000000001"
    "$arn_prefix:profile/00000000-0000-0000-0000-000000000002"
)
wrong_san=("${prepare[@]}")
wrong_san[5]=urn:improved-train:unexpected
if "${wrong_san[@]}" >"$temp_dir/error.log" 2>&1; then
    printf 'Se aceptó un SAN URI que no coincide.\n' >&2
    exit 1
fi
[[ ! -e $temp_dir/runtime ]]
wrong_key=("${prepare[@]}")
wrong_key[4]="$temp_dir/ca.key"
if "${wrong_key[@]}" >"$temp_dir/error.log" 2>&1; then
    printf 'Se aceptó una clave que no corresponde al certificado.\n' >&2
    exit 1
fi
[[ ! -e $temp_dir/runtime ]]
"${prepare[@]}" >/dev/null

export BUILD_INTEL_PKI_DIR="$temp_dir/runtime"
export BUILD_INTEL_PKI_GID
BUILD_INTEL_PKI_GID=$(id -g)
export BUILD_INTEL_PROBE_ENABLED=false
cat > "$temp_dir/offline.yml" <<'YAML'
services:
  api:
    network_mode: none
YAML
docker compose --env-file /dev/null -f docker-compose.build-intel.yml config --quiet
"${compose[@]}" config --quiet
"${compose[@]}" build api
container_started=true
"${compose[@]}" run -d --no-deps --name "$container" api >/dev/null

[[ $(docker inspect -f '{{.HostConfig.NetworkMode}}' "$container") == none ]]
[[ $(docker inspect -f '{{len .HostConfig.PortBindings}}' "$container") == 0 ]]
[[ $(docker inspect -f '{{range .Mounts}}{{if not .RW}}{{println .Destination}}{{end}}{{end}}' "$container" | sed '/^$/d' | sort) == \
    $'/run/build-intel/aws-config\n/run/build-intel/client.crt\n/run/build-intel/client.key' ]]
docker exec "$container" /bin/bash -ec '
    [[ $(id -u) != 0 ]]
    test -r /run/build-intel/aws-config
    test -r /run/build-intel/client.crt
    test -r /run/build-intel/client.key
    helper=/usr/local/bin/aws_signing_helper
    "$helper" version
    "$helper" read-certificate-data --certificate /run/build-intel/client.crt >/dev/null
    "$helper" sign-string --certificate /run/build-intel/client.crt --private-key /run/build-intel/client.key >/dev/null
'

for attempt in {1..40}; do
    if [[ $(docker inspect -f '{{.State.Health.Status}}' "$container") == healthy ]]; then
        printf 'Validación local aprobada. API healthy, PKI efímera, tres mounts RO, sin red ni puertos publicados.\n'
        exit 0
    fi
    [[ $(docker inspect -f '{{.State.Running}}' "$container") == true ]] || break
    sleep 1
done
docker logs --tail 30 "$container" >&2
exit 1
