#!/usr/bin/env bash
set -euo pipefail
umask 077

[[ ${1:-} == --authorized-f4c2 && $# == 1 ]] || {
    printf 'Uso: %s --authorized-f4c2, después de aprobar PKI y habilitar el stack de prueba.\n' "$0" >&2
    exit 2
}
[[ $(id -u) != 0 ]] || exit 2
for marker in CI GITHUB_ACTIONS GITLAB_CI TF_BUILD JENKINS_URL BUILDKITE CIRCLECI CODEBUILD_BUILD_ID; do
    [[ -z ${!marker:-} ]] || { printf 'No se permite ejecutar en CI.\n' >&2; exit 2; }
done
cd "$(dirname -- "$0")/.."
: "${BUILD_INTEL_PKI_DIR:?Configura el material autorizado fuera de Git}"
: "${BUILD_INTEL_PKI_GID:?Configura el grupo dedicado}"
: "${BUILD_INTEL_AWS_ROLE:?Indica el nombre exacto del rol SSO DataTester}"
[[ $BUILD_INTEL_PKI_DIR == /* ]] || exit 2

export BUILD_INTEL_RUNTIME_MANIFEST_DIRECTORY
mkdir -p -m 0700 ~/.local/state/improved-train-f4c2
BUILD_INTEL_RUNTIME_MANIFEST_DIRECTORY=$(mktemp -d ~/.local/state/improved-train-f4c2/run.XXXXXXXX)
touch "$BUILD_INTEL_RUNTIME_MANIFEST_DIRECTORY/.lock"
container="f4c2-${BUILD_INTEL_RUNTIME_MANIFEST_DIRECTORY##*.}"
printf 'Manifiestos: %s\n' "$BUILD_INTEL_RUNTIME_MANIFEST_DIRECTORY"
export BUILD_INTEL_RUNTIME_OPT_IN=true
compose=(docker compose --env-file /dev/null -p improved-train-f4c2-validation
    -f docker-compose.build-intel.yml -f docker-compose.build-intel-test.yml)
"${compose[@]}" config --quiet
"${compose[@]}" build api

cleanup() {
    local result=$?
    trap - EXIT INT TERM
    if docker container inspect "$container" >/dev/null 2>&1; then
        docker container rm -f "$container" >/dev/null || exit 1
    fi
    if compgen -G "$BUILD_INTEL_RUNTIME_MANIFEST_DIRECTORY/build-harness-*.json" >/dev/null; then
        if ! env -u AWS_ACCESS_KEY_ID -u AWS_SECRET_ACCESS_KEY -u AWS_SESSION_TOKEN -u AWS_PROFILE \
            -u AWS_DEFAULT_PROFILE -u AWS_ENDPOINT_URL -u AWS_ENDPOINT_URL_STS -u AWS_ENDPOINT_URL_DYNAMODB \
            AWS_EC2_METADATA_DISABLED=true BUILD_INTEL_RUNTIME_PHASE=cleanup \
            BUILD_INTEL_RUNTIME_ACCOUNT=549509005555 BUILD_INTEL_RUNTIME_REGION=us-east-1 \
            BUILD_INTEL_RUNTIME_TABLE=improved-train-builds-dev \
            BUILD_INTEL_AWS_OPT_IN=true BUILD_INTEL_AWS_PROFILE=improved-train-data-tester \
            dotnet test apps/api/tests/LolAnalyzer.IntegrationTests -c Release \
            --filter FullyQualifiedName~BuildRuntimeAwsTests --logger 'console;verbosity=detailed'; then
            printf 'Falló la limpieza. Se conserva el manifiesto.\n' >&2
            exit 1
        fi
    elif (( result == 0 )); then
        printf 'El escenario runtime terminó sin producir el manifiesto esperado.\n' >&2
        exit 1
    fi
    exit "$result"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
timeout --signal=TERM --kill-after=15s 22m "${compose[@]}" run --rm --no-deps --name "$container" --user "$(id -u):$(id -g)" api
