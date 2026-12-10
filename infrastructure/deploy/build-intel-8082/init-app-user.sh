#!/bin/bash
set -eu
app_password="$(cat /run/secrets/app_password)"
psql --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" --set=ON_ERROR_STOP=1 --set=app_password="$app_password" <<'SQL'
CREATE ROLE build_intel_app LOGIN PASSWORD :'app_password';
GRANT CONNECT ON DATABASE improved_train TO build_intel_app;
GRANT CREATE ON DATABASE improved_train TO build_intel_app;
GRANT USAGE, CREATE ON SCHEMA public TO build_intel_app;
SQL
unset app_password
