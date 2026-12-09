#!/usr/bin/env bash
set -euo pipefail

compose_file="infrastructure/test/docker-compose.dynamodb-local.yml"
compose_project="build-intel-dynamodb-local"
endpoint="http://127.0.0.1:18000"

cleanup() {
  docker compose -p "$compose_project" -f "$compose_file" down --volumes --remove-orphans >/dev/null 2>&1 || true
}
trap cleanup EXIT INT TERM

docker compose -p "$compose_project" -f "$compose_file" up -d --wait
DYNAMODB_LOCAL_ENDPOINT="$endpoint" dotnet test apps/api/tests/LolAnalyzer.IntegrationTests/LolAnalyzer.IntegrationTests.csproj \
  --no-restore --filter 'FullyQualifiedName~DynamoDbLocalIntegrationTests|FullyQualifiedName~BuildAggregationHarnessTests'
