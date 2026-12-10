# PostgreSQL 8082 — cierre técnico 2026-12-10

## Estado

Timeline: misma URL base americas, mismo Match ID global y header X-Riot-Token
que Detail. Comprobación directa actual: ambos retornan 403. No evidencia de
error de ruta exclusivo de Timeline; autenticación/acceso Riot pendiente.
401/403 persisten el detalle parcial y estacionan el trabajo hasta intervención,
sin reactivarlo por consultas o reinicios. No se declara #114 resuelta.
Recuperación: renovar/verificar la clave runtime por el procedimiento existente;
con API detenida, respaldar spool, retirar exclusivamente el fichero SHA256 del
Match ID autorizado; arrancar API y consultar su detalle para reencolar. No
activar un barrido automático ni borrar las filas parciales de PostgreSQL.

## Datos y vistas

Backup custom previo en ~/.local/state/build-intel-backups, modo 0600.
Cinco partidas QA archivadas en improved_train_fixtures; ocho partidas reales
preservadas en improved_train. improved_train_restore_test recibió un restore
completo validado: ocho partidas reales. Es una copia sensible con igual política
de acceso; eliminarla cuando termine la revisión. Tests solo improved_train_test.
La migración 004 añade is_synthetic y las once vistas solicitadas, apoyadas en
v_observations, que excluye QA, sintéticos, detalles incompletos y expirados.
Las vistas son internas: la API histórica permanece deshabilitada.
Orden de compra: v_champion_build_order muestra el ledger cronológico completo
(compra/venta/undo/destrucción) y ordinal acumulado de compras. No confundir ese
ordinal con inventario neto: el reconstruidor existente aplica ventas/undo;
la vista conserva esos eventos para que el consumidor reconstruya la secuencia.
Solo timelines completos alimentan esa vista. Winrate es frecuencia observada,
no causalidad ni probabilidad garantizada. Relaciones por equipos y rival de
línea solo cuando está identificado; no inferencias adicionales.

## Índices

Se conservan PK/FK y únicos por Match ID, participante, PUUID y evento;
ix_matches_recent, ix_participants_player e ix_events_participant_order.
Nuevo índice parcial ix_matches_expiry para limpieza TTL. EXPLAIN ANALYZE con
1000 partidas/10000 participantes usó índice existente para detalle por Match ID
(0.039 ms) y agregación secuencial para winrate (13.629 ms). No justifica aún
índices sobre Riot ID, campeón, parche, rol, resultado, runas o JSONB. No se
agregan índices redundantes. Revisar según carga real con pg_stat_statements
solo si se autoriza/configura posteriormente.

## Capacidad y retención

Se mantiene cupo 100/día y 30 días tanto DB como spool. Propuesta, no activada:
retención por parche parametrizable, manteniendo separación de observaciones
identificables (30 días) de agregados anonimizados por parche, previa revisión de
privacidad y autorización. No extender conservación de PUUID automáticamente.
Al cupo vigente: ~3000 partidas en ventana de 30 días.
Estimación para detalle + timeline + frames + índices: 0.1–1 MB/partida (depende
de duración y eventos); 1000: 0.1–1 GB; 10000: 1–10 GB; 100000: 10–100 GB;
1000000: 100 GB–1 TB. Reservar además WAL, espacio de vacuum y backups (2–3x).
Fixture simplificada de 100 eventos: 1000 partidas, 10000 participantes y
100000 eventos insertados por lotes en ~2.41 s; no incluye coste HTTP/SDK.
No extrapolar esa latencia al flujo real ni asumir tamaño completo sin frames.
CPU/RAM instantáneos tras pruebas: API 1.60%/154 MiB, PG 5.27%/126 MiB.

## Backups

backup.sh: pg_dump -Fc -Z6, rename atómico, SHA256, pg_restore --list,
flock y log results.log, directorio 0700 y ficheros 0600. Timer de usuario
build-intel-backup.timer diario 03:00, Persistent=true, jitter 5 min.
BUILD_INTEL_BACKUP_DIR configura destino local; BUILD_INTEL_BACKUP_RETENTION_DAYS
(default 14) configura retención. Timer requiere sesión de usuario activa;
para ejecución sin sesión verificar loginctl show-user dokker -p Linger.
Restauración independiente:

```sh
docker exec --user postgres build-intel-postgres-8082-postgres-1 createdb -U build_intel_owner restored_test
docker exec -i --user postgres build-intel-postgres-8082-postgres-1 pg_restore --exit-on-error --no-owner -U build_intel_owner -d restored_test < /ruta/backup.dump
```

No ejecutar restore.sh sobre improved_train sin decisión explícita: es destructivo.
Rollback de código: seleccionar build-intel-api:493a499 en BUILD_INTEL_IMAGE y
usar el Compose API existente; la migración 004 es aditiva, no requiere borrar
columnas/vistas ni restaurar datos. Backup previo preserva estado completo.

## Inspección

```sql
SELECT * FROM build_intelligence.v_capture_status;
SELECT * FROM build_intelligence.v_champion_role_winrate;
SELECT * FROM build_intelligence.v_champion_matchups;
SELECT * FROM build_intelligence.v_champion_build_order ORDER BY match_id,participant_id,timestamp_ms,event_id;
SELECT state,count(*) FROM build_intelligence.capture_jobs GROUP BY state;
SELECT relname,pg_total_relation_size(relid) FROM pg_statio_user_tables WHERE schemaname='build_intelligence';
SELECT indexname,indexdef FROM pg_indexes WHERE schemaname='build_intelligence';
EXPLAIN (ANALYZE,BUFFERS) SELECT * FROM build_intelligence.v_player_stats;
```

## Evidencia final

207 unitarias aprobadas, 2 omitidas; 91 integraciones aprobadas, 7 opt-ins
ajenos omitidos, todas sin Riot real ni AWS. Integración PostgreSQL incluye diez
SaveAsync concurrentes del mismo snapshot con resultado 10 participantes/1 evento.
Build Release cero warnings/errores. Migraciones 1–4 verificadas en test y 8082.
Once vistas evaluadas con EXPLAIN ANALYZE contra ocho partidas reales: 0.142–1.512 ms.
Estado final: ocho partidas reales, 80 participantes, ocho jobs parked por
acceso Timeline, ningún fixture QA en DB activa. Reinicio controlado conserva
cola y datos, API healthy. Linger=yes habilitado para ejecutar timer sin sesión.
SHA de runtime: 1518290. Frontend existente sin cambios, HTTP 200 LAN.
