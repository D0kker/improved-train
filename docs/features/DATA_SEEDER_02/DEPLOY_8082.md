# Activación privada 8082 — 2026-12-10

API desplegada desde `7ebd5a5` con imagen `echo-data-seeder-api:7ebd5a5`.
Imagen anterior conservada: `echo-champion-insights-api:8ef1701`.
Solo se recreó `echo-task113-sandbox-api-1`. Web, PostgreSQL, redes, volúmenes,
secretos, rate limits, capacidad 100 y retención 30 días se conservaron.
`DailyNewMatchLimit=0`, `ApplyMigrationsOnStartup=false`; sin DDL ni migraciones.

Estado privado y rollback: `/home/dokker/.local/state/data-seeder-02`.
Backup `backups/improved_train-20261210T232318Z.dump` verificado por checksum y
lectura completa sin restauración. Spool respaldado antes del cambio.

| Registro                    |  Antes | Después de recuperar la cuota |
| --------------------------- | -----: | ----------------------------: |
| Partidas                    |    100 |                           193 |
| Participantes               |  1.000 |                         1.930 |
| Timelines completos         |     93 |                           173 |
| Eventos                     | 88.045 |                       178.953 |
| Frames                      | 30.580 |                        59.400 |
| Grupos de builds observados |  1.000 |                         1.928 |
| Filas de build order        | 38.150 |                        73.482 |

Los conteos son snapshots; el crawler sigue activo. Los 100 Match ID anteriores
siguen presentes. Consultas de duplicados de partidas, participantes y eventos:
cero. No se borraron datos mediante mantenimiento manual.

Se verificaron 93 trabajos diferidos por cuota (intentos 0, reintento a las
00:00:01 UTC), coincidentes con `quota_rejected=93` anterior. Se adelantó solo
su próximo intento con la API detenida; snapshots e intentos se conservaron.
Después del arranque, el backend registra 93 admisiones nuevas y 80 capturas
completas, sin `quota_rejected`, `persistence_error` ni `rejected_capacity`.
Las métricas son por proceso y se reinician al recrearlo.

Quedan 20 trabajos de timeline parcial con razón `malformed-event-or-frame`;
se conservan las validaciones y los reintentos/aparcados normales, sin convertir
la falta de calidad del origen en completitud ficticia. Siete ya eran parciales
antes de esta historia. Su reparación no forma parte del cambio de cuota.

El checkpoint contenía 39 consultas ausentes tanto de DB como de spool. Se creó
un lote privado para reconsulta serial a 45 segundos: esos IDs no son prueba de
rechazo por cuota/capacidad; también pueden corresponder a modalidades excluidas.
El backend conserva sus reglas de elegibilidad. Tras detener el crawler viejo,
se inició un único reemplazo bajo el mismo `flock` y checkpoint, con la opción
`--replay-file`; al terminar ese lote continúa hacia el objetivo original 1.000.
El script local anterior no se sobrescribió. No es una segunda instancia.

Salud Docker y API `/health`, `/health/ready`: OK. Tier List, Insights y sus dos
endpoints de datos: HTTP 200. 8080, 8081, 8083 y todos los otros contenedores
conservaron ID/imagen/StartedAt y responden; previews sin intervención.

Validación: restore/build Release sin advertencias, 255 pruebas unitarias y
138 de integración aprobadas; 2 y 7 omisiones de harness opt-in respectivamente.
Se habilitó PostgreSQL de pruebas para las pruebas nuevas y las pruebas relacionales
existentes. Siete pruebas Python sin Riot aprobadas; formato .NET,
`docker compose config` y `git diff --check` aprobados. No cambió el frontend.

La autorización de uso privado fue confirmada por el PO durante esta sesión;
no se declara verificación independiente de su registro privado en Riot.
