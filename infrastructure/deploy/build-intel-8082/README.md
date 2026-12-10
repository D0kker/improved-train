# Build Intelligence PostgreSQL para 8082

La base `improved_train` corre en `postgres:18.7-bookworm`, en red privada Docker `build-intel-postgres-private` y volumen `build-intel-postgres-8082`. No publica 5432. La API usa usuario limitado `build_intel_app`, secreto de contraseña de solo lectura y su propio spool durable de archivos `echo-task113-build-intel-queue`.

Las contraseñas viven únicamente en `/run/user/1000/build-intel-postgres` (directorio tmpfs, modo 0700; archivos modo 0444 para lectura por el contenedor). La clave Riot no se copia y se conserva en el `runtime.env` preexistente. No se usa AWS ni SSO con proveedor PostgreSQL.

## Inspección

```sh
docker exec -i --user postgres build-intel-postgres-8082-postgres-1 \
  psql -U build_intel_owner -d improved_train < infrastructure/deploy/build-intel-8082/inspect.sql
```

Las pruebas sintéticas dejan fixtures disponibles: `QA-POSTGRES-20261210` (persistencia relacional), `QA-POSTGRES-QUEUE-20261210` (reanudación de cola) y `QA-4793d09d5d0c42a8b4ef0f135de91d1f-auto` (captura que entró por GET detalle y procesó diez jugadores, compras y otro evento). No se llamó a Riot. Cada fixture tiene diez participantes y ledger `complete`. Filtra por su ID para inspeccionarlo. Participantes y eventos se consultan desde `build_intelligence.participants` y `build_intelligence.timeline_events`; estado de trabajos en `build_intelligence.capture_jobs`.

## Backup y restore

```sh
infrastructure/deploy/build-intel-8082/backup.sh
infrastructure/deploy/build-intel-8082/restore.sh /data/backups/build-intel-8082/improved_train-YYYYMMDDTHHMMSSZ.dump
```

El backup contiene datos personales derivados y debe almacenarse con acceso restringido. El procedimiento guarda el dump con modo 0600. El spool durable está en un volumen separado; se debe respaldar de forma coordinada con PostgreSQL para recuperación consistente.

## Operación

```sh
export BUILD_INTEL_SECRET_DIR=/run/user/1000/build-intel-postgres
export BUILD_INTEL_RUNTIME_ENV=/run/user/1000/build-intel-8082/runtime.env
docker compose -f infrastructure/deploy/build-intel-8082/postgres.compose.yml ps
docker compose -f infrastructure/deploy/build-intel-8082/api.compose.yml ps
```

El rollback de API registrado restaura el manifiesto e imagen exactos que estaban activos antes de PostgreSQL (`build-intel-api:7ce86be`); web y DB no se recrean:

```sh
docker compose --env-file /run/user/1000/build-intel-8082/runtime.env \
  -p echo-task113-sandbox \
  -f /home/dokker/.local/state/project-echo-main-refresh/8082-postgresql-local-api-rollback.compose.json \
  up -d --no-deps --force-recreate api
```

Para las migraciones, la API ejecuta SQL versionado al arrancar. La retención borra partidas vencidas cada seis horas; configuración de piloto máxima: 30 días. Captura se mantiene `SyntheticDataOnly=true` y `RealDataAuthorized=false` hasta resolver requisitos y autorización Riot.
