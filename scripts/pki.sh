#!/usr/bin/env bash
set -euo pipefail
umask 077

repo_root=$(cd -- "$(dirname -- "$0")/.." && pwd -P)
pki_root=${PKI_ROOT:-/data/pki/improved-train-dev}
compose_file="$repo_root/docker-compose.pki.yml"
image="improved-train-pki:1.0.0"
uid=$(id -u)
gid=$(id -g)

fail() { printf '%s\n' "$*" >&2; exit 1; }
[[ $uid != 0 ]] || fail "Ejecuta PKI con la cuenta propietaria, no como root."
[[ $pki_root == /* && $pki_root != *$'\n'* ]] || fail "PKI_ROOT debe ser una ruta absoluta de una sola línea."
[[ ! -L $pki_root ]] || fail "PKI_ROOT no puede ser un symlink."

ensure_tree() {
    local dir owner mode
    if [[ ! -e $pki_root ]]; then mkdir -m 0700 -p -- "$pki_root"; fi
    [[ -d $pki_root && ! -L $pki_root ]] || fail "PKI_ROOT debe ser un directorio real."
    owner=$(stat -c %u -- "$pki_root")
    mode=$(stat -c %a -- "$pki_root")
    [[ $owner == "$uid" && $mode == 700 ]] || fail "PKI_ROOT debe pertenecer al usuario actual y tener modo 0700; no se corrige automáticamente."
    for dir in ca issued csr crl db client-private backups config; do
        if [[ ! -e $pki_root/$dir ]]; then mkdir -m 0700 -- "$pki_root/$dir"; fi
        [[ -d $pki_root/$dir && ! -L $pki_root/$dir ]] || fail "Directorio inválido: $pki_root/$dir"
        owner=$(stat -c %u -- "$pki_root/$dir")
        mode=$(stat -c %a -- "$pki_root/$dir")
        [[ $owner == "$uid" && $mode == 700 ]] || fail "$pki_root/$dir debe pertenecer al usuario actual y tener modo 0700."
    done
    if [[ ! -e $pki_root/config/ca.cnf ]]; then
        install -m 0600 -- "$repo_root/infrastructure/pki/ca.cnf" "$pki_root/config/ca.cnf"
    else
        [[ -f $pki_root/config/ca.cnf && ! -L $pki_root/config/ca.cnf ]] || fail "config/ca.cnf debe ser un archivo regular."
        cmp -s -- "$repo_root/infrastructure/pki/ca.cnf" "$pki_root/config/ca.cnf" ||
            fail "La configuración existente difiere; no se sobrescribe. Revísala y respalda antes de actualizar manualmente."
        [[ $(stat -c %u -- "$pki_root/config/ca.cnf") == "$uid" ]] || fail "config/ca.cnf debe pertenecer al propietario."
        (( (8#$(stat -c %a -- "$pki_root/config/ca.cnf") & 077) == 0 )) || fail "config/ca.cnf no puede ser accesible por grupo/otros."
    fi
}

usage() {
    cat <<'EOF'
Uso: scripts/pki.sh COMANDO [argumentos]

  build                         Construye improved-train-pki:1.0.0
  init                          Crea el árbol privado; no crea CA ni claves
  init-ca                       Genera CA RSA-4096 cifrada, vigencia 5 años
  client-key-csr ID             Clave RSA-3072 y CSR con el CN runtime exacto
  sign ID                       Firma el CSR ID con perfil fijo, vigencia 90 días
  verify ID                     Verifica cadena, CN, SAN, extensiones y pareja
  expiry                        Muestra vencimientos de CA y certificados emitidos
  renew ID                      Genera una pareja nueva y un certificado de reemplazo
  revoke ID [MOTIVO]            Revoca un emitido y regenera la CRL
  gen-crl                       Genera y verifica la CRL (14 días)
  backup                        Backup cifrado, firmado y con certificado público
  restore BACKUP_ID             Recuperación en un árbol PKI vacío

Árbol por defecto: /data/pki/improved-train-dev
El passphrase de CA/backup siempre se solicita desde el TTY de OpenSSL.
No se acepta por argumento, variable de entorno ni archivo en operaciones normales.
EOF
}

if [[ ${1:-} == build ]]; then
    docker build --pull=false --tag "$image" "$repo_root/infrastructure/pki"
    exit
fi
if [[ ${1:-} == init ]]; then
    ensure_tree
    printf 'Árbol PKI privado listo en %s. No se creó material criptográfico.\n' "$pki_root"
    exit
fi
[[ $# -gt 0 ]] || { usage; exit 2; }
ensure_tree
docker image inspect "$image" >/dev/null 2>&1 || fail "Falta la imagen $image; ejecuta scripts/pki.sh build."
export PKI_ROOT="$pki_root" PKI_UID="$uid" PKI_GID="$gid"
docker compose --project-directory "$repo_root" -f "$compose_file" run \
    --rm --name improved-train-pki --no-deps pki "$@"
