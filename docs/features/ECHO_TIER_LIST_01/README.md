# ECHO-TIER-LIST-01 — Champion Intelligence

Implementación desde `origin/main` **396aa6a88b4cde3010afd7b947576cdc5e1b16fd**, rama
`feature/echo-tier-list-01`, worktree `/tmp/improved-train-echo-tier-list-01`.

## Arquitectura y fuente

PostgreSQL `build_intelligence` es la única fuente de estadísticas. La ruta
`GET /api/v1/champions/tier-list` usa `ITierListDataSource` y una consulta Npgsql
parametrizada, asíncrona, cancelable y sin N+1. Reutiliza el pool registrado o,
para ejecutar solo lectura sin inicializar captura/migraciones/retención,
acepta `TierList:PostgreSql:ConnectionString` y `PasswordFile`. No requiere
nuevas dependencias, DynamoDB, Riot API, DDL, índices ni vistas materializadas.

`TierListStatistics` pertenece a Application. Reutiliza `BuildStatisticsEngine.Wilson`,
con corrección del producto entero que desbordaba en muestras grandes. Calcula
porcentajes completos, asigna S+–D por tasa observada y aplica después el filtro
de cero victorias. El frontend solo redondea la presentación a dos decimales y
busca nombres sobre el resultado recibido. Todos agrega observaciones por ID;
un rol concreto agrega por ID y rol normalizado. No promedia tasas.

El nombre es un atributo de presentación (`max(championName)` determinista);
no sustituye al ID. Roles MID/BOT/ADC/SUPPORT se normalizan; desconocidos entran
en Todos, sin asignarlos a una posición inventada. La identidad del participante
está protegida por PK `(match_id, participant_id)` y UNIQUE `(match_id, puuid)`.
El JOIN usa `matches.match_id` único; no multiplica observaciones. Se excluyen
resultados NULL, partidas expiradas y partidas marcadas sintéticas. La comprobación
opcional del marcador sintético tolera esquemas anteriores sin esa columna.

## API

Ejemplo:

```http
GET /api/v1/champions/tier-list?role=TOP&patch=16.24&queueId=420&region=la1&minimumGames=30&includeZeroWins=false&sortBy=wilson
```

| Parámetro       | Comportamiento                                                                                               |
| --------------- | ------------------------------------------------------------------------------------------------------------ |
| role            | ALL por defecto; TOP/JUNGLE/MIDDLE/BOTTOM/UTILITY y aliases reconocidos                                      |
| patch           | major.minor; omitido elige el mayor parche numérico disponible; `unknown` selecciona solo parche desconocido |
| queueId         | entero no negativo; omitido elige la menor cola disponible en el parche efectivo                             |
| region          | región de plataforma observada; omitida agrega regiones y la UI indica Todos                                 |
| minimumGames    | 1–1000000; umbral operativo de elegibilidad, no exclusión de filas                                           |
| includeZeroWins | false por defecto; únicamente filtra la lista visible                                                        |
| sortBy          | wilson por defecto, o winRate; siempre conserva el orden de secciones S+, S, A, B, C, D                      |

No se mezclan parches ni colas: la respuesta informa el contexto efectivo. Los
metadatos provienen de `matches.snapshot.patch`, `snapshot.queueId` y
`platform_region`. El contexto incluye opciones verificadas disponibles.
No se interpreta un parche desconocido como el actual.

Contrato JSON: `context` contiene `role`, `patch`, `queueId`, `region`,
`generatedAt`, `minimumGames`, `includeZeroWins`, `sortBy`, `availablePatches`,
`availableQueues`, `availableRegions`. `summary` contiene
`totalChampionRoleEntries`, `visibleEntries`, `hiddenZeroWinEntries`,
`eligibleEntries`, `provisionalEntries`, `distinctMatches`.
`champions[]` contiene `championId`, `championName`, `role`, `games`, `wins`,
`losses`, `winRate`, `wilsonLower95`, `wilsonUpper95`, `tier`, `sampleStatus`.
Las tasas están en 0–100, sin redondear. Estado: PROVISIONAL o ELIGIBLE.
Los resúmenes se calculan antes de ocultar ceros; partidas usa DISTINCT match_id.
Con ALL, totalChampionRoleEntries cuenta campeones agregados entre roles.
No se retorna PUUID, Riot ID, participantes ni payloads originales.

400: filtros inválidos, desconocidos o repetidos. 503: DB/configuración no
disponible. 504: timeout. Cancelación del navegador se propaga hasta Npgsql.
Un corpus vacío responde 200 con lista vacía, sin cifras sustitutas.
Timeout SQL 10 s, presupuesto del endpoint 12 s, navegador 15 s.

`TierList:MinimumGames` = 30; `TierList:CacheSeconds` = 120 (acotado 60–300).
Caché local acotada a 128 snapshots y exclusión de consultas simultáneas repetidas.
Clave normalizada por rol, parche/cola solicitados o su selección predeterminada,
y región. Orden, umbral y visibilidad reutilizan el snapshot. Las selecciones
predeterminadas se resuelven nuevamente al expirar el TTL; sus claves son
independientes de las solicitudes explícitas. generatedAt es la fecha del snapshot
cacheado, no la fecha de la última partida. Nueva información aparece en las
consultas posteriores a la expiración, sin modificar código.

## UX y validación

Reutiliza SiteHeader, Container, Card, Badge, StatCard, SectionHeader,
ChampionIcon, LoadingState, EmptyState y StatusMessage. Navegación compartida,
estado activo, filtros en URL, ES/EN/PT-BR, disclosure Wilson por teclado y
retratos mediante proxy/catalogo Data Dragon existente. Sin secretos en cliente.

Validación: suite frontend 137 pruebas; .NET 236 unitarias aprobadas y 2 omitidas,
103 integraciones aprobadas y 10 omitidas opt-in de infraestructura/benchmarks.
Las pruebas nuevas cubren Wilson, cero divisiones, muestra grande, límites sin
redondear, orden estable, filtro de ceros y resumen, cancelación de conexión,
validación HTTP, errores, timeout y corpus vacío. SQL ejecutado con VALUES
controlados sin DDL ni lectura de datos reales prueba roles, agregado ALL,
NULLs, contexto, sintéticos, ceros y conteo de partidas distintas.

```bash
python3 scripts/tier-list/verify-sql.py
npm --prefix apps/web test
npm --prefix apps/web run lint
npm --prefix apps/web run type-check
API_BASE_URL=http://127.0.0.1:18096 npm --prefix apps/web run build
dotnet test apps/api/tests/LolAnalyzer.UnitTests -c Release
dotnet test apps/api/tests/LolAnalyzer.IntegrationTests -c Release
dotnet format LolAnalyzer.slnx --verify-no-changes --no-restore
docker compose config --quiet
git diff --check
```

EXPLAIN (ANALYZE, BUFFERS), dentro de transacción READ ONLY sobre el corpus
existente: planificación 1,257 ms; ejecución 1,765 ms. PK e índices de matches y
participants confirmados en pg_indexes. Con este volumen, scans/agregados
pequeños son apropiados; no se justifica DDL. El plan es evidencia local,
no un benchmark de volúmenes futuros.

Capturas reales del preview: [desktop](captures/tier-list-1672.png),
[móvil](captures/tier-list-390.png), [Home desktop](captures/home-1672.png),
[Home móvil](captures/home-390.png), [matriz DOM](captures/results.json).
Se comparan shell, fuente Inter, superficies, acento mint y header compartidos.
Desktop distribuye las métricas horizontalmente; móvil compacta posiciones en
una grilla y filas en dos bloques, conservando victorias, derrotas y confianza.
Matriz 1672×941, 1440×900, 1366×768, 1024×768, 768×1024 y 390×844:
sin overflow ni superposición; controles de al menos 44×44 (checkbox usa etiqueta
clicable completa). Navegación desde Home y disclosure comprobados con teclado.
Esto no sustituye una evaluación manual completa con lector de pantalla.

El script de captura requiere Playwright de herramientas, no una dependencia
productiva: `PLAYWRIGHT_MODULE` permite indicar el módulo ya instalado.

## Preview y operación

Preview exclusivo loopback: **http://127.0.0.1:18095/tier-list**; API en
`127.0.0.1:18096`. Los puertos se comprobaron libres antes de usarlos.
API con proveedor de captura Disabled y solo configuración TierList PostgreSql;
credenciales existentes recuperadas del runtime en memoria, sin escribirlas.
La conexión impone `default_transaction_read_only=on`. No se ejecutan migraciones,
retención, ingesta ni llamadas Riot. No se modificaron imágenes ni despliegues
8080–8083. El acceso privado LAN también está disponible en
`http://192.168.100.50:18095/tier-list`, mediante una segunda instancia web
ligada explícitamente a esa IP. La API permanece en loopback; no hay bind
comodín ni exposición a Internet. Página y proxy API responden HTTP 200 por LAN.

Por cuota de usuario de `/tmp`, solo los bin/obj/.next generados están enlazados
al directorio privado de artefactos `/data/projects/echo-tier-list-01-artifacts`.
No se limpiaron worktrees ni artefactos ajenos. Los patrones gitignore también
excluyen esos enlaces. El worktree usa sparse-checkout para omitir capturas
históricas de releases anteriores; las referencias siguen en Git.

## Límites y futuro

El corpus es observado y sesgado por las partidas almacenadas, no representa a
la población de LoL. ELIGIBLE es un mínimo operativo, no certeza. La clasificación
por tasa puede colocar muestras pequeñas en S+; Wilson y PROVISIONAL muestran
esa incertidumbre sin cambiar los tiers acordados.
No hay ingesta nueva ni exposición pública. El 403 Account-V1 no interviene en
esta ruta. Data Dragon puede fallar y conserva fallback textual; no garantiza
catálogo del mismo parche histórico. Antes de escalar: medir con corpus mayor,
considerar caché por dimensión/invalidación y evaluar índices solo con evidencia.
Build recommendations, sinergias, matchups, ML y migraciones cloud quedan fuera
del alcance y pendientes de futuras historias del PO.

## SQL final

SQL ejecutado por Npgsql, con parámetros tipados role/text, patch/text,
queue/integer y region/text; los parámetros ausentes se envían como NULL.

```sql
WITH contexts AS MATERIALIZED (
  SELECT match_id, NULLIF(snapshot->>'patch','') AS patch,
         NULLIF(snapshot->>'queueId','')::integer AS queue_id, platform_region AS region
  FROM build_intelligence.matches m
  WHERE (expires_at IS NULL OR expires_at > now())
    AND COALESCE((to_jsonb(m)->>'is_synthetic')::boolean,false)=false
), selected_patch AS (
  SELECT CASE WHEN @patch='unknown' THEN NULL ELSE COALESCE(@patch,
    (SELECT patch FROM contexts ORDER BY string_to_array(patch,'.')::int[] DESC NULLS LAST LIMIT 1)) END AS patch
), selected_context AS (
  SELECT s.patch, COALESCE(@queue,(SELECT min(queue_id) FROM contexts c
    WHERE c.patch IS NOT DISTINCT FROM s.patch)) AS queue_id FROM selected_patch s
), observations AS MATERIALIZED (
  SELECT p.match_id,p.champion_id,p.won,NULLIF(p.performance->>'championName','') AS champion_name,
    CASE upper(trim(p.role)) WHEN 'MID' THEN 'MIDDLE' WHEN 'ADC' THEN 'BOTTOM'
      WHEN 'BOT' THEN 'BOTTOM' WHEN 'SUPPORT' THEN 'UTILITY'
      WHEN 'TOP' THEN 'TOP' WHEN 'JUNGLE' THEN 'JUNGLE' WHEN 'MIDDLE' THEN 'MIDDLE'
      WHEN 'BOTTOM' THEN 'BOTTOM' WHEN 'UTILITY' THEN 'UTILITY' ELSE 'UNKNOWN' END AS role
  FROM build_intelligence.participants p JOIN contexts m USING(match_id) CROSS JOIN selected_context s
  WHERE p.won IS NOT NULL AND m.patch IS NOT DISTINCT FROM s.patch
    AND m.queue_id IS NOT DISTINCT FROM s.queue_id AND (@region IS NULL OR m.region=@region)
), filtered AS MATERIALIZED (
  SELECT * FROM observations WHERE @role='ALL' OR role=@role
), grouped AS (
  SELECT champion_id, CASE WHEN @role='ALL' THEN 'ALL' ELSE role END AS role,
    COALESCE(max(champion_name),'#'||champion_id::text) AS champion_name,
    count(*)::integer AS games, count(*) FILTER(WHERE won)::integer AS wins
  FROM filtered GROUP BY champion_id,CASE WHEN @role='ALL' THEN 'ALL' ELSE role END
)
SELECT jsonb_build_object(
  'patch',(SELECT patch FROM selected_context),'queueId',(SELECT queue_id FROM selected_context),
  'region',@region,'distinctMatches',(SELECT count(DISTINCT match_id) FROM filtered),
  'patches',COALESCE((SELECT jsonb_agg(patch ORDER BY patch DESC) FROM (SELECT DISTINCT COALESCE(patch,'unknown') AS patch FROM contexts) p),'[]'),
  'queues',COALESCE((SELECT jsonb_agg(queue_id ORDER BY queue_id) FROM (SELECT DISTINCT queue_id FROM contexts WHERE queue_id IS NOT NULL) q),'[]'),
  'regions',COALESCE((SELECT jsonb_agg(region ORDER BY region) FROM (SELECT DISTINCT region FROM contexts) r),'[]'),
  'entries',COALESCE((SELECT jsonb_agg(jsonb_build_object('championId',champion_id,'championName',champion_name,
    'role',role,'games',games,'wins',wins)) FROM grouped),'[]'))::text

```
