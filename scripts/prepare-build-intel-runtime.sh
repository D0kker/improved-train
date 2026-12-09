#!/usr/bin/env bash
set -euo pipefail
umask 077

fail() { printf '%s\n' "$*" >&2; exit 1; }

if [[ $# != 7 ]]; then
    fail "Uso: $0 DIRECTORIO_NUEVO CA_PEM CERT_PEM KEY_PEM SAN_URI TRUST_ANCHOR_ARN PROFILE_ARN"
fi

destination=$1
ca=$2
certificate=$3
key=$4
expected_san_uri=$5
trust_anchor_arn=$6
profile_arn=$7
account=549509005555
region=us-east-1
role=improved-train-builds-runtime-dev
arn_prefix="arn:aws:rolesanywhere:$region:$account"
uuid='[[:xdigit:]]{8}(-[[:xdigit:]]{4}){3}-[[:xdigit:]]{12}'
[[ $trust_anchor_arn =~ ^$arn_prefix:trust-anchor/$uuid$ ]] || fail "ARN inválido para el trust anchor de Development."
[[ $profile_arn =~ ^$arn_prefix:profile/$uuid$ ]] || fail "ARN inválido para el perfil de Development."
[[ ${#expected_san_uri} -le 256 && $expected_san_uri =~ ^[a-zA-Z][a-zA-Z0-9+.-]*:[a-zA-Z0-9_.:/@+=-]+$ ]] ||
    fail "El SAN URI debe coincidir con RuntimeCertificateSanUri de IaC."

parent=$(realpath -e -- "$(dirname -- "$destination")")
[[ -d $parent ]] || fail "El directorio padre debe existir."
if git -C "$parent" rev-parse --is-inside-work-tree >/dev/null 2>&1; then
    fail "Prepara el material fuera del repositorio."
fi
destination="$parent/$(basename -- "$destination")"
gid=$(id -g)
[[ $gid != 0 ]] || fail "Ejecuta con un grupo primario dedicado distinto de root."

for input in "$ca" "$certificate" "$key"; do
    [[ -f $input && -r $input ]] || fail "La CA, el certificado y la clave deben ser archivos legibles."
done
key_mode=$(stat -Lc '%a' -- "$key")
(( (8#$key_mode & 077) == 0 )) || fail "La clave de entrada debe ser privada al propietario (0400 o 0600)."

mkdir -m 0700 -- "$destination"
cleanup() {
    rm -f -- "$destination/aws-config" "$destination/client.crt" "$destination/client.key"
    rmdir -- "$destination"
}
trap cleanup EXIT
trap 'exit 1' HUP INT TERM

openssl x509 -in "$certificate" -out "$destination/client.crt"
openssl pkey -in "$key" -passin pass: -out "$destination/client.key"
leaf="$destination/client.crt"
leaf_subject=$(openssl x509 -in "$leaf" -noout -subject -nameopt RFC2253)
[[ $leaf_subject == "subject=CN=$role" ]] || fail "El subject esperado es CN=$role."
leaf_extensions=$(openssl x509 -in "$leaf" -noout -ext basicConstraints,keyUsage)
[[ $leaf_extensions == *CA:FALSE* && $leaf_extensions == *"Digital Signature"* ]] ||
    fail "El certificado cliente debe declarar CA:FALSE y Digital Signature."
leaf_san=$(openssl x509 -in "$leaf" -noout -ext subjectAltName 2>/dev/null)
[[ ${leaf_san#*$'\n'    } == "URI:$expected_san_uri" ]] || fail "Se esperaba exactamente el SAN URI indicado."
ca_extensions=$(openssl x509 -in "$ca" -noout -ext basicConstraints,keyUsage)
[[ $ca_extensions == *CA:TRUE* && $ca_extensions == *"Certificate Sign"* ]] ||
    fail "La CA debe declarar CA:TRUE y Certificate Sign."
openssl verify -x509_strict -auth_level 2 -verify_depth 0 -trusted "$ca" "$leaf" >/dev/null
openssl x509 -in "$leaf" -checkend 0 -noout >/dev/null
cert_pubkey=$(openssl x509 -in "$leaf" -pubkey -noout)
key_pubkey=$(openssl pkey -in "$destination/client.key" -pubout)
[[ $cert_pubkey == "$key_pubkey" ]] || fail "La clave privada no coincide con el certificado cliente."

cat > "$destination/aws-config" <<PROFILE
[profile improved-train-runtime]
region = $region
credential_process = /usr/local/bin/aws_signing_helper credential-process --certificate /run/build-intel/client.crt --private-key /run/build-intel/client.key --trust-anchor-arn $trust_anchor_arn --profile-arn $profile_arn --role-arn arn:aws:iam::$account:role/$role
PROFILE
chgrp -- "$gid" "$destination/aws-config" "$destination/client.crt" "$destination/client.key"
chmod 0440 -- "$destination/aws-config" "$destination/client.crt" "$destination/client.key"
trap - EXIT HUP INT TERM
printf 'export BUILD_INTEL_PKI_DIR=%q\nexport BUILD_INTEL_PKI_GID=%q\n' "$destination" "$gid"
