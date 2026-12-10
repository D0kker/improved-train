# ECHO-TIER-LIST-02 — clasificación Wilson 95 %

Actualiza el mismo Draft PR #159 y la rama `feature/echo-tier-list-01`.
Base original: `396aa6a88b4cde3010afd7b947576cdc5e1b16fd`.
HEAD verificado antes de esta iteración: `43d738bee4f6665e8f16e063ad6b1b5d6fce7856`.
`origin/main` sigue en la base original. Worktree existente limpio reutilizado:
`/tmp/improved-train-echo-tier-list-01`.

## Modelo estadístico oficial

Cada registro representa exclusivamente **champion_id + normalized_role**.
ALL omite el filtro de posición; nunca suma posiciones distintas. MID se
normaliza a MIDDLE, ADC/BOT a BOTTOM, SUPPORT a UTILITY y el resto a UNKNOWN.
El nombre se obtiene del atributo de presentación championName, no identifica
el registro. SQL mantiene victorias, derrotas y partidas de cada combinación.

`TierListStatistics` reutiliza `BuildStatisticsEngine.Wilson`, con
z=1.959963984540054. **El límite inferior Wilson 95 % × 100 determina el tier**:
S+ ≥54, S ≥52, A ≥50, B ≥48, C ≥46 y D <46. Valores completos en los cálculos;
solo la UI redondea a dos decimales. El Win Rate observado informa y únicamente
interviene como desempate, no en la asignación del tier. No hay mínimo de partidas
ni estados/badges de elegibilidad.

| Victorias/partidas | Wilson inferior aproximado | Tier |
| ------------------ | -------------------------- | ---- |
| 1/1                | 20,65 %                    | D    |
| 2/2                | 34,24 %                    | D    |
| 4/4                | 51,01 %                    | A    |
| 5/5                | 56,55 %                    | S+   |
| 55/100             | 45,24 %                    | D    |
| 550/1000           | 51,90 %                    | A    |

Orden oficial: tier S+, S, A, B, C, D; después Wilson inferior descendente,
Win Rate descendente, partidas descendentes, ID de campeón ascendente y rol
ordinal ascendente. No hay orden alternativo. Una combinación con cero
victorias es D y se oculta por defecto **después** de calcular los resúmenes.
Mostrarla no modifica denominadores. Partidas distintas usa DISTINCT match_id,
no el número de participantes ni la suma de partidas de todas las filas.

## Arquitectura y SQL

PostgreSQL `build_intelligence` sigue siendo la única fuente. Una consulta
Npgsql parametrizada, asíncrona y cancelable reutiliza el pool existente o la
conexión exclusiva `TierList:PostgreSql:ConnectionString` / `PasswordFile`.
Esta última permite ejecutar solo lectura sin iniciar captura, migraciones o
retención. Sin dependencias, migraciones, índices, vistas ni escrituras nuevas.

El JOIN entre participants y matches usa match_id único. La PK de participantes
es (match_id,participant_id) y también existe UNIQUE(match_id,puuid); por tanto
el JOIN no duplica observaciones. Se excluyen resultados NULL, partidas
expiradas y partidas marcadas sintéticas, tolerando esquemas sin ese marcador.
No se mezclan parches ni colas: el contexto efectivo siempre se informa.

## Contrato API actualizado

```http
GET /api/v1/champions/tier-list?role=TOP&patch=16.24&queueId=420&region=la1&includeZeroWins=false
```

| Parámetro       | Comportamiento                                                                                |
| --------------- | --------------------------------------------------------------------------------------------- |
| role            | ALL por defecto, o TOP/JUNGLE/MIDDLE/BOTTOM/UTILITY; admite aliases existentes                |
| patch           | major.minor, o unknown para aislar parche desconocido; omitido elige el mayor parche numérico |
| queueId         | entero no negativo; omitido elige la menor cola disponible en el parche efectivo              |
| region          | región de plataforma; omitida incluye regiones y la UI indica Todos                           |
| includeZeroWins | false por defecto; cambia solo la visibilidad                                                 |

Los parámetros retirados de la versión anterior se rechazan con HTTP 400,
igual que parámetros desconocidos/repetidos. No se ignoran silenciosamente.

- `context`: role, patch, queueId, region, generatedAt, includeZeroWins,
  availablePatches, availableQueues, availableRegions.
- `summary`: totalChampionRoleEntries, visibleEntries, hiddenZeroWinEntries,
  distinctMatches. El total cuenta combinaciones campeón–rol incluso con ALL.
- `champions[]`: championId, championName, role, games, wins, losses, winRate,
  wilsonLower95, wilsonUpper95, tier. Porcentajes en 0–100 sin redondear.

No se devuelven identidades de jugadores, datos privados ni payloads originales.
Corpus vacío: 200 con lista vacía. Configuración/DB inaccesible: 503.
Timeout: 504. Cancelación se propaga hasta Npgsql. Timeout SQL 10 s,
presupuesto del endpoint 12 s y navegador 15 s.

Caché local existente acotada a 128 snapshots, TTL configurable mediante
`TierList:CacheSeconds` (120 por defecto, acotado 60–300). Clave por rol,
parche/cola solicitados o selección predeterminada, y región. Visibilidad
reutiliza el snapshot; generatedAt refleja su fecha real. No hace falta cambiar
código para incorporar nuevas observaciones tras expirar el TTL.

## Frontend, pruebas y evidencia

Se preservan identidad Echo, SiteHeader, Container, Card, Badge de conteo,
StatCard, SectionHeader, ChampionIcon, estados de carga/error/vacío, filtros
URL y ES/EN/PT-BR. Cada fila muestra posición real, partidas, victorias,
derrotas, Win Rate y Wilson. La UI usa directamente `tier` del backend.
El KPI identifica combinaciones campeón–posición, sin presentarlas como
campeones únicos. Se retiraron controles y columnas de elegibilidad y orden.

Pruebas nuevas: seis ejemplos oficiales; límites exactos sin redondear;
muestras de una partida; ceros; orden estable por campeón y rol; contratos sin
campos obsoletos; todos los roles; contextos; privacidad; vacío; cancelación y
timeout. Fixtures SQL con VALUES se ejecutan dentro de READ ONLY sin leer
filas reales ni crear objetos. Verifican que ALL separa un campeón en TOP y
MIDDLE, normalización, UNKNOWN, colas, parches, regiones y conteos distintos.

Comandos de validación:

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

Resultados locales: **242 unitarias .NET, 111 integraciones y 138 pruebas
frontend aprobadas**. Se omiten 2 benchmarks unitarios y 10 pruebas opt-in de
infraestructura. Lint, tipos, builds, formato, fixtures SQL, Compose config y
diff-check aprobados. Estado CI: véase el PR #159.
[Desktop](captures/tier-list-1672.png), [móvil](captures/tier-list-390.png) y
[matriz DOM](captures/results.json). El script `scripts/tier-list/capture.mjs`
usa Playwright de herramientas mediante PLAYWRIGHT_MODULE; no añade dependencia
productiva. Verifica seis resoluciones, overflow, superposición, controles de
44 px, navegación desde Home y disclosure por teclado. Sin columnas vacías
reservadas para badges retirados. La evaluación asistiva manual completa
continúa fuera de esta comprobación automatizada.

## Preview y restricciones

Preview privado: **http://192.168.100.50:18095/tier-list**, también accesible
por loopback. API exclusivamente `127.0.0.1:18096`, con conexión forzada a
`default_transaction_read_only=on` y proveedor de captura Disabled.
Credenciales existentes recuperadas del runtime en memoria. Sin cambios en
PostgreSQL, ingesta, imágenes ni despliegues 8080–8083. Sin Riot API ni
DynamoDB para esta pantalla y sin exposición pública.

Los bin/obj/.next están enlazados a
`/data/projects/echo-tier-list-01-artifacts` por cuota temporal. No se limpiaron
artefactos ajenos. El worktree conserva sparse-checkout de capturas históricas.

Wilson aporta un criterio conservador bajo el modelo binomial; no corrige el
sesgo de selección del corpus ni la dependencia entre observaciones de una
partida. No es una predicción ni una garantía de rendimiento. La definición
oficial permite S+ con cinco victorias de cinco partidas. Las nuevas
observaciones pueden cambiar el tier en ambas direcciones. No se añaden otros
algoritmos ni límites de muestra. Builds, sinergias, matchups y ML siguen fuera
de alcance.

## SQL final

Parámetros Npgsql tipados: role/text, patch/text, queue/integer, region/text.
Valores ausentes se envían como NULL.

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
      WHEN 'BOTTOM' THEN 'BOTTOM' WHEN 'UTILITY' THEN 'UTILITY' ELSE 'UNKNOWN' END AS normalized_role
  FROM build_intelligence.participants p JOIN contexts m USING(match_id) CROSS JOIN selected_context s
  WHERE p.won IS NOT NULL AND m.patch IS NOT DISTINCT FROM s.patch
    AND m.queue_id IS NOT DISTINCT FROM s.queue_id AND (@region IS NULL OR m.region=@region)
), filtered AS MATERIALIZED (
  SELECT * FROM observations WHERE @role='ALL' OR normalized_role=@role
), grouped AS (
  SELECT champion_id, normalized_role AS role,
    COALESCE(max(champion_name),'#'||champion_id::text) AS champion_name,
    count(*)::integer AS games, count(*) FILTER(WHERE won)::integer AS wins
  FROM filtered GROUP BY champion_id, normalized_role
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

## Despliegue privado 8082

Por autorización posterior del PO se publicó en 8082, sin merge:
**http://192.168.100.50:8082/tier-list**. API y web saludables desde
`5db681fa495f59ef531f36609441cd3165ce6632`, imágenes
`echo-tier-list-api:5db681f` y `echo-tier-list-web:5db681f`.
`BuildIntelligence:PostgreSql:ApplyMigrationsOnStartup=false` evita registrar el
servicio de migraciones al recrear la API contra el esquema existente. El valor
por defecto sigue siendo true para mantener compatibilidad. Las pruebas verifican
ambos modos sin conectar ni escribir a PostgreSQL.
El build web usa `--build-arg API_BASE_URL=http://build-intel-api:8080` para fijar
el destino correcto de los rewrites; no es un secreto. La API conserva su pool,
configuración y persistencia existentes. No se modifica la base ni se amplía
la autorización de ingesta. Los puertos 8080/8081/8083 quedan fuera del despliegue.

La página y el endpoint proxied responden HTTP 200 con el contrato Wilson
actual. Las versiones del esquema permanecen 1–5. Se verificaron IDs, imágenes
y fechas de arranque de todos los demás contenedores sin cambios; 8080/8081/8083
conservan HTTP 200. Las imágenes anteriores y manifiestos de rollback se
conservan en `/home/dokker/.local/state/echo-tier-list-8082/`, sin secretos.
Los manifiestos requieren los valores runtime existentes al recrear servicios;
no deben imprimirse ni guardarse credenciales para ejecutarlos.

Chromium confirmó el despliegue en las seis resoluciones sin overflow ni
solapamientos y con controles de 44 px: [matriz de 8082](captures/deployed-8082-results.json).

## Mejora UX — nombres de cola y puntaje de tier

La UI reutiliza el helper compartido `queueLabel` en opciones y contexto:
Draft normal, Clasificatoria Solo/Dúo, Clasificatoria Flexible, ARAM y Juego
rápido, con equivalentes EN/PT-BR y fallback Cola/Queue/Fila seguido del ID.
Se corrige además la traducción portuguesa de Draft para distinguirla de Blind
Pick. Los valores enviados al backend y sincronizados con URL siguen siendo IDs.

El porcentaje `wilsonLower95` se presenta como **Puntaje de tier** (Tier score /
Pontuação de tier), con texto accesible que explica que asigna el tier y no
predice resultados. Comparte estructura strong, tamaño 1.25rem y peso del Win
Rate; usa exclusivamente el token dorado `--echo-gold`. El Win Rate conserva
su color y comportamiento. No hay cambios estadísticos, SQL, API o dependencias.

Validación: suite frontend 141 pruebas; nombres de las cinco colas, fallback,
cambio de filtro por ID y nuevo label comprobados en ES/EN/PT-BR. Lint, tipos,
build y Prettier aprobados. Chromium comprueba seis resoluciones: ambas métricas
20 px y peso igual, puntaje dorado rgb(232,197,106), sin overflow/solapamientos y
controles de al menos 44 px. [Desktop](captures-ux/tier-list-1672.png),
[móvil](captures-ux/tier-list-390.png), [medidas](captures-ux/results.json).

Preview de esta mejora: `http://192.168.100.50:18095/tier-list`.
No se publica esta iteración en 8080–8083 ni se hace merge. El despliegue 8082
mencionado arriba conserva su versión anterior, 5db681f.
