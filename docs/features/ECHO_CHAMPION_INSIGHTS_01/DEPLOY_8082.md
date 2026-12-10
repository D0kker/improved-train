# DEPLOY-ECHO-8082 — 2026-12-10

Desplegado exclusivamente en http://192.168.100.50:8082 desde la revisión validada
`8ef170101508cdd9c822617592d4c74027bb4a9d`, PR Draft #160 apilado sobre #159.
Los cuatro jobs de CI estaban aprobados antes de construir. Sin merge.

| Servicio | Imagen anterior conservada | Imagen actual |
|---|---|---|
| API `echo-task113-sandbox-api-1` | `echo-tier-list-api:5db681f` | `echo-champion-insights-api:8ef1701` |
| Web `echo-match-ux-04-sandbox-web-1` | `echo-tier-list-web:5db681f` | `echo-champion-insights-web:8ef1701` |

Construcción aislada en `/data/projects/improved-train-deploy-insights-8ef1701`.
Rewrites de Next verificados hacia `http://build-intel-api:8080`.
Configuración efectiva preservada: redes/aliases, mounts, secretos runtime,
retención/captura Riot, healthchecks y reinicio. Migraciones al arranque `false`.
PostgreSQL no fue recreado ni reiniciado; no se ejecutaron migraciones ni DDL.

## Respaldo y rollback

Estado privado: `/home/dokker/.local/state/echo-champion-insights-8082-8ef1701`.
Backup `backups/improved_train-20261210T214553Z.dump`, 3.135.881 bytes,
checksum verificado y lectura completa con pg_restore sin restauración.
Cola archivada en `queue-before.tar.gz`; volumen original
`echo-task113-build-intel-queue` conservado. Manifiestos API/web y rollback
conservados sin valores de secretos; el ejecutor obtiene esos valores en memoria.
Rollback automático preparado para fallo de Compose, salud o validación crítica;
no fue necesario ejecutarlo. No se borraron imágenes anteriores.

## Validaciones posteriores

- API `/health` y `/health/ready`: OK; Docker API/web healthy.
- HTTP 200 en `/tier-list`, API tier-list, `/champions/45` y API insights bajo
  rol MIDDLE, patch 16.24 y queueId 400.
- Veigar: 5 partidas, 2 victorias, 3 derrotas, WR 40%, Wilson inferior
  11.762077423264783%, tier D: coincidencia entre endpoints, API del preview
  existente y PostgreSQL mediante SELECT.
- Tiers por Wilson comprobados; contextos y datos privados verificados.
- Colas con nombres legibles; Puntaje de tier dorado y WR mint, ambos 20px/700.
- Seis resoluciones: 1672×941, 1440×900, 1366×768, 1024×768, 768×1024 y
  390×844. Sin overflow, solapamientos ni acciones menores de 44px.
- Tres secciones de Insights, navegación por teclado, métricas consistentes y
  regreso con filtros verificados. Capturas y JSON en `captures/` del estado privado.
- Conteos iniciales: 91 partidas / 910 participantes / 80.424 eventos.
  Finales: 93 / 930 / 82.380; la captura automática existente siguió activa.
  No se ejecutaron escrituras manuales. Los conteos no constituyen por sí solos
  una auditoría fila por fila; se conserva el backup completo previo.
- Todos los demás contenedores conservaron ID, imagen y StartedAt, incluido
  PostgreSQL. 8080, 8081 y 8083 responden HTTP 200. Previews sin intervención.
- Sin marcadores de error fatal durante el arranque de API/web.

Las muestras siguen siendo observaciones históricas limitadas; asociaciones de
objetos y matchups no representan causalidad ni counters universales.
