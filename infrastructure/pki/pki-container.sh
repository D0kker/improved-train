#!/bin/sh
set -eu
umask 077

CA_DIR=/pki/ca
CA_KEY=$CA_DIR/private/ca.key
CA_CERT=$CA_DIR/ca.crt
CONFIG=/pki/config/ca.cnf
ISSUED=/pki/issued
CSR_DIR=/pki/csr
CLIENT_KEYS=/pki/client-private
CRL_DIR=/pki/crl
DB_DIR=/pki/db
BACKUP_DIR=/pki/backups
SAN_URI=spiffe://improved-train/dev/worker-1/build-runtime
CN=improved-train-builds-runtime-dev
CA_DAYS=1825
CLIENT_DAYS=90
CRL_DAYS=14
TEST_MODE=${PKI_TEST_MODE:-false}
TEST_PASS=/run/pki-test-password

fail() { printf '%s\n' "$*" >&2; exit 1; }
require_file() { [ -f "$1" ] || fail "No existe el archivo requerido: $1"; }
valid_id() {
    case "$1" in
        ''|.|..|*[!A-Za-z0-9._-]*) return 1 ;;
        *) [ "${#1}" -le 64 ] ;;
    esac
}
test_pass_available() {
    [ "$TEST_MODE" = true ] || return 1
    [ -r "$TEST_PASS" ] || fail "PKI_TEST_MODE requiere el passphrase efímero montado en /run/pki-test-password."
}
openssl_genkey() {
    if [ "$TEST_MODE" = true ]; then
        test_pass_available
        openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:4096 -aes-256-cbc -pass file:"$TEST_PASS" -out "$1"
    else
        openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:4096 -aes-256-cbc -out "$1"
    fi
}
openssl_ca_req() {
    if [ "$TEST_MODE" = true ]; then
        test_pass_available
        openssl req -new -x509 -sha256 -days "$CA_DAYS" -config "$CONFIG" -passin file:"$TEST_PASS" -key "$CA_KEY.tmp" -out "$CA_CERT.tmp"
    else
        openssl req -new -x509 -sha256 -days "$CA_DAYS" -config "$CONFIG" -key "$CA_KEY.tmp" -out "$CA_CERT.tmp"
    fi
}
ca_command() {
    if [ "$TEST_MODE" = true ]; then
        test_pass_available
        openssl ca -config "$CONFIG" -passin file:"$TEST_PASS" "$@"
    else
        openssl ca -config "$CONFIG" "$@"
    fi
}
openssl_sign_backup() {
    if [ "$TEST_MODE" = true ]; then
        test_pass_available
        openssl dgst -sha256 -sign "$CA_KEY" -passin file:"$TEST_PASS" -out "$2" "$1"
    else
        openssl dgst -sha256 -sign "$CA_KEY" -out "$2" "$1"
    fi
}
openssl_encrypt_backup() {
    if [ "$TEST_MODE" = true ]; then
        test_pass_available
        openssl enc -aes-256-cbc -salt -pbkdf2 -iter 600000 -pass file:"$TEST_PASS" -in "$1" -out "$2"
    else
        openssl enc -aes-256-cbc -salt -pbkdf2 -iter 600000 -in "$1" -out "$2"
    fi
}
openssl_decrypt_backup() {
    if [ "$TEST_MODE" = true ]; then
        test_pass_available
        openssl enc -d -aes-256-cbc -pbkdf2 -iter 600000 -pass file:"$TEST_PASS" -in "$1" -out "$2"
    else
        openssl enc -d -aes-256-cbc -pbkdf2 -iter 600000 -in "$1" -out "$2"
    fi
}
assert_ready_tree() {
    require_file "$CONFIG"
    [ -d "$CA_DIR" ] || fail "Falta el directorio ca; ejecuta init primero."
    [ -d "$ISSUED" ] && [ -d "$CSR_DIR" ] && [ -d "$CRL_DIR" ] && [ -d "$DB_DIR" ] || fail "Árbol PKI incompleto."
}
assert_ca() {
    require_file "$CA_KEY"
    require_file "$CA_CERT"
    openssl x509 -in "$CA_CERT" -checkend 0 -noout >/dev/null || fail "La CA está vencida."
}
assert_encrypted_ca_key() {
    grep -q 'BEGIN ENCRYPTED PRIVATE KEY' "$CA_KEY" || fail "La clave de CA no está cifrada; se rehúsa continuar."
}
assert_leaf_subject_san() {
    cert=$1
    subject=$(openssl x509 -in "$cert" -noout -subject -nameopt RFC2253)
    [ "$subject" = "subject=CN=$CN" ] || fail "El subject no coincide con CN=$CN."
    san_output=$(openssl x509 -in "$cert" -noout -ext subjectAltName 2>/dev/null)
    san_line=$(printf '%s\n' "$san_output" | tail -n 1 | sed 's/^[[:space:]]*//')
    [ "$san_line" = "URI:$SAN_URI" ] || fail "El SAN URI no coincide exactamente con $SAN_URI."
    extensions=$(openssl x509 -in "$cert" -noout -ext basicConstraints,keyUsage)
    printf '%s\n' "$extensions" | grep -q 'CA:FALSE' || fail "El certificado de workload no declara CA:FALSE."
    printf '%s\n' "$extensions" | grep -q 'Digital Signature' || fail "El certificado de workload no declara Digital Signature."
}
verify_cert_file() {
    cert=$1
    openssl verify -x509_strict -auth_level 2 -verify_depth 0 -trusted "$CA_CERT" "$cert"
    openssl x509 -in "$cert" -checkend 0 -noout >/dev/null || fail "El certificado de workload está vencido."
    assert_leaf_subject_san "$cert"
}
verify_client_key() {
    id=$1
    cert=$ISSUED/$id.crt
    key=$CLIENT_KEYS/$id.key
    require_file "$key"
    cert_pub=$(mktemp /tmp/cert-pub.XXXXXX)
    key_pub=$(mktemp /tmp/key-pub.XXXXXX)
    trap 'rm -f "$cert_pub" "$key_pub"' EXIT HUP INT TERM
    openssl x509 -in "$cert" -pubkey -noout > "$cert_pub"
    openssl pkey -in "$key" -pubout > "$key_pub"
    cmp -s "$cert_pub" "$key_pub" || fail "La clave cliente no coincide con el certificado."
    rm -f "$cert_pub" "$key_pub"
    trap - EXIT HUP INT TERM
}
do_gen_crl() {
    assert_ca
    tmp=$CRL_DIR/.ca.crl.$$.tmp
    [ ! -e "$CRL_DIR/ca.crl" ] || :
    ca_command -gencrl -out "$tmp"
    openssl crl -in "$tmp" -CAfile "$CA_CERT" -verify -noout >/dev/null
    openssl crl -in "$tmp" -noout -lastupdate -nextupdate -crlnumber
    mv -f "$tmp" "$CRL_DIR/ca.crl"
    chmod 0600 "$CRL_DIR/ca.crl"
}
do_init_ca() {
    assert_ready_tree
    if [ -e "$CA_KEY" ] || [ -e "$CA_CERT" ] || [ -e "$CA_KEY.tmp" ] || [ -e "$CA_CERT.tmp" ]; then
        fail "La CA o un archivo temporal ya existe; no se sobrescribe. Inspecciona y recupera manualmente."
    fi
    if [ -e "$DB_DIR/index.txt" ] || [ -e "$DB_DIR/serial" ] || [ -e "$DB_DIR/crlnumber" ]; then
        [ -f "$DB_DIR/index.txt" ] && [ -f "$DB_DIR/serial" ] && [ -f "$DB_DIR/crlnumber" ] ||
            fail "La base OpenSSL está incompleta; se rehúsa sobrescribirla."
        [ ! -s "$DB_DIR/index.txt" ] && [ "$(cat "$DB_DIR/serial")" = 1000 ] && [ "$(cat "$DB_DIR/crlnumber")" = 1000 ] ||
            fail "La base OpenSSL ya contiene estado; no se reinicializa ni sobrescribe."
    else
        : > "$DB_DIR/index.txt"
        printf '1000\n' > "$DB_DIR/serial"
        printf '1000\n' > "$DB_DIR/crlnumber"
        chmod 0600 "$DB_DIR/index.txt" "$DB_DIR/serial" "$DB_DIR/crlnumber"
    fi
    mkdir -m 0700 "$CA_DIR/private"
    trap 'rm -f "$CA_KEY.tmp" "$CA_CERT.tmp"' EXIT HUP INT TERM
    openssl_genkey "$CA_KEY.tmp"
    chmod 0600 "$CA_KEY.tmp"
    openssl_ca_req
    chmod 0644 "$CA_CERT.tmp"
    openssl x509 -in "$CA_CERT.tmp" -checkend 0 -noout >/dev/null
    cert_ext=$(openssl x509 -in "$CA_CERT.tmp" -noout -ext basicConstraints,keyUsage)
    printf '%s\n' "$cert_ext" | grep -q 'CA:TRUE' || fail "La CA no declara CA:TRUE."
    printf '%s\n' "$cert_ext" | grep -q 'Certificate Sign' || fail "La CA no declara keyCertSign."
    [ "$(wc -c < "$CA_CERT.tmp")" -le 4096 ] || fail "El certificado de CA excede 4096 bytes."
    mv "$CA_KEY.tmp" "$CA_KEY"
    mv "$CA_CERT.tmp" "$CA_CERT"
    trap - EXIT HUP INT TERM
    assert_encrypted_ca_key
    openssl x509 -in "$CA_CERT" -noout -fingerprint -sha256 -dates -subject
    do_gen_crl
    printf 'CA Development creada. La clave cifrada queda en /data/pki/improved-train-dev/ca/private/ca.key.\n'
}
do_client_key_csr() {
    assert_ready_tree
    id=$1
    valid_id "$id" || fail "ID inválido; usa 1–64 caracteres alfanuméricos, punto, guion o guion bajo."
    assert_ca
    key=$CLIENT_KEYS/$id.key
    csr=$CSR_DIR/$id.csr
    [ ! -e "$key" ] && [ ! -e "$csr" ] || fail "La clave o CSR ya existe; no se sobrescribe."
    key_tmp=$key.tmp
    csr_tmp=$csr.tmp
    trap 'rm -f "$key_tmp" "$csr_tmp"' EXIT HUP INT TERM
    openssl req -new -newkey rsa:3072 -noenc -sha256 -subj "/CN=$CN" -keyout "$key_tmp" -out "$csr_tmp"
    openssl req -in "$csr_tmp" -verify -noout -subject -nameopt RFC2253
    chmod 0600 "$key_tmp" "$csr_tmp"
    mv "$key_tmp" "$key"
    mv "$csr_tmp" "$csr"
    trap - EXIT HUP INT TERM
    printf 'Clave cliente (privada): %s\nCSR para entregar al custodio: %s\n' "$key" "$csr"
}
do_sign() {
    assert_ready_tree
    id=$1
    valid_id "$id" || fail "ID inválido."
    assert_ca
    assert_encrypted_ca_key
    openssl x509 -in "$CA_CERT" -checkend 7776000 -noout >/dev/null || fail "La CA no conservará 90 días de vigencia; iniciar rotación."
    csr=$CSR_DIR/$id.csr
    cert=$ISSUED/$id.crt
    require_file "$csr"
    [ ! -e "$cert" ] || fail "El certificado destino ya existe; no se sobrescribe."
    openssl req -in "$csr" -verify -noout >/dev/null
    subject=$(openssl req -in "$csr" -noout -subject -nameopt RFC2253)
    [ "$subject" = "subject=CN=$CN" ] || fail "El CSR debe tener únicamente CN=$CN."
    tmp=$cert.tmp
    trap 'rm -f "$tmp"' EXIT HUP INT TERM
    if [ "$TEST_MODE" = true ]; then
        ca_command -batch -in "$csr" -out "$tmp" -notext || fail "OpenSSL rechazó la firma de prueba."
    else
        ca_command -in "$csr" -out "$tmp" -notext || fail "OpenSSL no firmó el CSR."
    fi
    chmod 0644 "$tmp"
    verify_cert_file "$tmp"
    cert=$ISSUED/$id.crt
    mv "$tmp" "$cert"
    trap - EXIT HUP INT TERM
    openssl x509 -in "$cert" -noout -serial -fingerprint -sha256 -dates -subject -ext basicConstraints,keyUsage,subjectAltName
    printf 'Certificado emitido: %s\n' "$cert"
}
do_verify() {
    assert_ready_tree
    id=$1
    valid_id "$id" || fail "ID inválido."
    assert_ca
    cert=$ISSUED/$id.crt
    require_file "$cert"
    verify_cert_file "$cert"
    verify_client_key "$id"
    openssl x509 -in "$cert" -noout -serial -fingerprint -sha256 -dates -subject -ext subjectAltName
    printf 'Cadena, identidad y pareja cliente verificadas.\n'
}
do_expiry() {
    assert_ready_tree
    if [ -f "$CA_CERT" ]; then
        printf 'CA '
        openssl x509 -in "$CA_CERT" -noout -enddate -fingerprint -sha256
    else
        printf 'CA: no inicializada\n'
    fi
    for cert in "$ISSUED"/*.crt; do
        [ -f "$cert" ] || continue
        printf '%s ' "${cert##*/}"
        openssl x509 -in "$cert" -noout -enddate -serial
        if ! openssl x509 -in "$cert" -checkend 2592000 -noout >/dev/null; then
            printf '  AVISO: vencido o vence en 30 días\n'
        fi
    done
    if [ -f "$CRL_DIR/ca.crl" ]; then
        printf 'CRL '
        openssl crl -in "$CRL_DIR/ca.crl" -noout -lastupdate -nextupdate -crlnumber
    fi
}
do_renew() {
    old_id=$1
    valid_id "$old_id" || fail "ID inválido."
    require_file "$ISSUED/$old_id.crt"
    timestamp=$(date -u +%Y%m%dT%H%M%SZ)
    new_id="renew-$timestamp"
    do_client_key_csr "$new_id"
    do_sign "$new_id"
    printf 'Renovación preparada: anterior=%s nuevo=%s. Revoca el anterior solo tras validar instalación.\n' "$old_id" "$new_id"
}
do_revoke() {
    assert_ready_tree
    id=$1
    reason=${2:-keyCompromise}
    valid_id "$id" || fail "ID inválido."
    case "$reason" in
        unspecified|keyCompromise|CACompromise|affiliationChanged|superseded|cessationOfOperation|certificateHold) ;;
        *) fail "Motivo de revocación no admitido." ;;
    esac
    assert_ca
    assert_encrypted_ca_key
    cert=$ISSUED/$id.crt
    require_file "$cert"
    openssl verify -x509_strict -auth_level 2 -verify_depth 0 -no_check_time -trusted "$CA_CERT" "$cert" >/dev/null
    assert_leaf_subject_san "$cert"
    ca_command -revoke "$cert" -crl_reason "$reason"
    do_gen_crl
    printf 'Revocación y CRL local completadas para %s. Importa la CRL actualizada al Trust Anchor y verifica el rechazo en AWS.\n' "$id"
}
do_backup() {
    assert_ready_tree
    assert_ca
    assert_encrypted_ca_key
    stamp=$(date -u +%Y%m%dT%H%M%SZ)
    base=$BACKUP_DIR/improved-train-dev-$stamp
    archive=$base.tar.gz.enc
    signature=$archive.sig
    public_cert=$archive.ca.crt
    [ ! -e "$archive" ] && [ ! -e "$signature" ] && [ ! -e "$public_cert" ] || fail "El nombre de backup ya existe."
    work=$(mktemp -d /tmp/pki-backup.XXXXXX)
    trap 'rm -rf "$work"' EXIT HUP INT TERM
    tar -czf "$work/pki.tar.gz" -C /pki ca issued csr crl db config
    openssl_encrypt_backup "$work/pki.tar.gz" "$work/pki.tar.gz.enc"
    openssl_sign_backup "$work/pki.tar.gz.enc" "$work/pki.tar.gz.enc.sig"
    pub=$work/ca-public.pem
    openssl x509 -in "$CA_CERT" -pubkey -noout > "$pub"
    openssl dgst -sha256 -verify "$pub" -signature "$work/pki.tar.gz.enc.sig" "$work/pki.tar.gz.enc"
    cp "$work/pki.tar.gz.enc" "$archive"
    cp "$work/pki.tar.gz.enc.sig" "$signature"
    cp "$CA_CERT" "$public_cert"
    chmod 0600 "$archive" "$signature" "$public_cert"
    trap - EXIT HUP INT TERM
    rm -rf "$work"
    printf 'Backup cifrado y firmado:\n  %s\n  %s\nCertificado público de verificación:\n  %s\n' "$archive" "$signature" "$public_cert"
}
do_restore() {
    assert_ready_tree
    id=$1
    valid_id "$id" || fail "ID de backup inválido."
    archive=$BACKUP_DIR/$id.tar.gz.enc
    signature=$archive.sig
    public_cert=$archive.ca.crt
    require_file "$archive"
    require_file "$signature"
    require_file "$public_cert"
    for dir in ca issued csr crl db; do
        [ -z "$(find "/pki/$dir" -mindepth 1 -print -quit)" ] || fail "La ruta /pki/$dir no está vacía; recuperación cancelada."
    done
    openssl x509 -in "$public_cert" -noout >/dev/null || fail "El certificado público de verificación es inválido."
    temp=$(mktemp -d /tmp/pki-restore.XXXXXX)
    trap 'rm -rf "$temp"' EXIT HUP INT TERM
    openssl x509 -in "$public_cert" -pubkey -noout > "$temp/ca-public.pem"
    openssl dgst -sha256 -verify "$temp/ca-public.pem" -signature "$signature" "$archive"
    openssl_decrypt_backup "$archive" "$temp/pki.tar.gz"
    tar -tzf "$temp/pki.tar.gz" > "$temp/list"
    while IFS= read -r item; do
        case "$item" in
            ca|ca/*|issued|issued/*|csr|csr/*|crl|crl/*|db|db/*|config|config/*) ;;
            *) fail "Entrada fuera del árbol PKI en backup: $item" ;;
        esac
    done < "$temp/list"
    mkdir "$temp/unpacked"
    tar -xzf "$temp/pki.tar.gz" -C "$temp/unpacked"
    cmp -s "$temp/unpacked/ca/ca.crt" "$public_cert" || fail "El certificado CA interior difiere del certificado de verificación."
    cmp -s "$temp/unpacked/config/ca.cnf" "$CONFIG" || fail "El backup usa una configuración distinta; no se mezcla con la configuración actual."
    for dir in ca issued csr crl db; do cp -a "$temp/unpacked/$dir/." "/pki/$dir/"; done
    assert_ca
    assert_encrypted_ca_key
    openssl x509 -in "$CA_CERT" -noout -fingerprint -sha256 -dates
    rm -rf "$temp"
    trap - EXIT HUP INT TERM
    printf 'Recuperación terminada en un árbol que estaba vacío; verifica serie, base OpenSSL y CRL antes de emitir.\n'
}
do_selftest() {
    [ "$TEST_MODE" = true ] || fail "selftest solo está disponible dentro del harness efímero."
    assert_ready_tree
    test_pass_available
    do_init_ca
    original_id=selftest-leaf
    do_client_key_csr "$original_id"
    do_sign "$original_id"
    do_verify "$original_id"
    do_renew "$original_id"
    renewed_id=$new_id
    do_verify "$renewed_id"
    do_expiry
    do_revoke "$original_id" keyCompromise
    id=$original_id
    do_backup
    openssl crl -in "$CRL_DIR/ca.crl" -CAfile "$CA_CERT" -verify -noout >/dev/null
    if openssl verify -crl_check -CRLfile "$CRL_DIR/ca.crl" -CAfile "$CA_CERT" "$ISSUED/$id.crt" >/tmp/revoked-check.log 2>&1; then
        fail "El certificado revocado no fue rechazado por la CRL."
    fi
    archive=$(find "$BACKUP_DIR" -maxdepth 1 -type f -name '*.tar.gz.enc' | head -n 1)
    [ -n "$archive" ] || fail "No se encontró el backup efímero."
    sig=$archive.sig
    pubcert=$archive.ca.crt
    work=$(mktemp -d /tmp/pki-restore-check.XXXXXX)
    openssl_decrypt_backup "$archive" "$work/pki.tar.gz"
    tar -xzf "$work/pki.tar.gz" -C "$work"
    cmp -s "$work/ca/ca.crt" "$pubcert" || fail "Backup efímero restaurado con CA inconsistente."
    [ -f "$work/db/index.txt" ] && [ -f "$work/db/serial" ] && [ -f "$work/db/crlnumber" ] || fail "Faltan archivos de estado OpenSSL en el backup."
    if openssl verify -crl_check -CRLfile "$work/crl/ca.crl" -CAfile "$work/ca/ca.crt" "$work/issued/$id.crt" >/tmp/revoked-backup-check.log 2>&1; then
        fail "La recuperación efímera no conserva la revocación en su CRL."
    fi
    rm -rf "$work"
    printf 'PKI_SELFTEST=PASS; CA cifrada, CSR, firma 90d, verificación, renovación cliente, CRL, revocación y backup cifrado/firmado/restaurado.\n'
}

command=${1:-help}
case "$command" in
    help|-h|--help) usage ;;
    init-ca) [ "$#" -eq 1 ] || fail "init-ca no acepta argumentos."; do_init_ca ;;
    client-key-csr) [ "$#" -eq 2 ] || fail "Uso: client-key-csr ID"; do_client_key_csr "$2" ;;
    sign) [ "$#" -eq 2 ] || fail "Uso: sign ID"; do_sign "$2" ;;
    verify) [ "$#" -eq 2 ] || fail "Uso: verify ID"; do_verify "$2" ;;
    expiry) [ "$#" -eq 1 ] || fail "expiry no acepta argumentos."; do_expiry ;;
    renew) [ "$#" -eq 2 ] || fail "Uso: renew ID"; do_renew "$2" ;;
    revoke) [ "$#" -ge 2 ] && [ "$#" -le 3 ] || fail "Uso: revoke ID [reason]"; do_revoke "$2" "${3:-keyCompromise}" ;;
    gen-crl) [ "$#" -eq 1 ] || fail "gen-crl no acepta argumentos."; do_gen_crl ;;
    backup) [ "$#" -eq 1 ] || fail "backup no acepta argumentos."; do_backup ;;
    restore) [ "$#" -eq 2 ] || fail "Uso: restore ID_DE_BACKUP"; do_restore "$2" ;;
    selftest) [ "$#" -eq 1 ] || fail "selftest no acepta argumentos."; do_selftest ;;
    *) fail "Comando desconocido: $command" ;;
esac
