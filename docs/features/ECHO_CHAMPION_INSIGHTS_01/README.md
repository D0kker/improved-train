# ECHO-CHAMPION-INSIGHTS-01

Rama aislada `feature/echo-champion-insights-01`, desde el HEAD verificado de
Tier List `5fc667c9dfac0156c1e3dbb8159602bd66ac729c`. `origin/main` verificado:
`396aa6a88b4cde3010afd7b947576cdc5e1b16fd`. [PR Draft #160](https://github.com/D0kker/improved-train/pull/160) apilado contra
`feature/echo-tier-list-01`; no modifica el PR #159, su worktree ni los despliegues.

## Funcionalidad y arquitectura

Cada fila de Tier List incorpora un enlace semántico al extremo derecho,
con chevron, foco visible, etiqueta localizada y área mínima 44×44.
`/champions/{id}?role=MIDDLE&patch=16.24&queueId=400` conserva la posición real
incluso con ALL. Región ausente sigue sin filtro. El retorno guarda rol, parche,
cola, región, búsqueda y visibilidad de ceros en un parámetro `back` limitado a
una lista permitida. El enlace de regreso siempre empieza por `/tier-list`;
no acepta destinos externos ni parámetros arbitrarios.

```mermaid
flowchart LR
  T[Tier List: campeón y rol] --> N[Next: Champion Insights]
  N --> A[API de lectura: DTO tipado]
  A --> C[Caché acotada por contexto]
  C --> P[Pool Npgsql compartido]
  P --> D[PostgreSQL: una consulta y snapshot]
  A --> S[Application: cálculo compartido con Tier List]
```

La cabecera muestra campeón, rol, tier, contexto efectivo y fecha. Partidas
analizadas cuenta Match ID distintos; se informa también el número de
observaciones del campeón. Victorias, derrotas, Win Rate mint y puntaje dorado
se calculan sobre las participaciones válidas. Tres secciones independientes
muestran hasta 3 configuraciones de runas, 5 objetos y 5 enfrentamientos
observados desfavorables, con tamaños de muestra y cobertura propios.

Reutiliza shell, tipografía, tokens y componentes Echo; `ChampionIcon`,
`useItemCatalog`, catálogo localizado y sprites existentes. Si falta catálogo,
se muestran IDs respaldados por la observación, sin nombres inventados. Runas
se presentan textualmente por ID porque no existe un catálogo reutilizable de
nombres de runas validado en esta implementación. No se añaden dependencias.
ES/EN/PT-BR. Cada sección tiene carga, error y vacío; ausencia de una no oculta
las otras. Un fallo de catálogo solo degrada los nombres/iconos de objetos.

## Estadística y calidad

El resumen llama a **TierListStatistics.CalculateChampion**, utilizado también
por Tier List. Wilson usa exclusivamente `BuildStatisticsEngine.Wilson` al 95 %.
Mismos umbrales oficiales: S+ ≥54, S ≥52, A ≥50, B ≥48, C ≥46 y D <46, aplicados
al límite inferior sin redondear. No hay mínimo de partidas ni elegibilidad.
Cero victorias sigue dando D; la ficha no oculta sus observaciones.

Ambas consultas comparten `ChampionObservationSql.Prefix`: parche, cola, región,
normalización de rol y exclusiones. Además de sintéticos y expirados, se exige
`detail_complete` y se excluye el prefijo QA, como en `v_observations`. Se aplica
el mismo criterio a Tier List para evitar discrepancias entre ficha y lista.
No cambia Wilson ni su clasificación. En la inspección inicial del corpus real
no había partidas incompletas ni QA, por lo que esta alineación no retiró datos
reales existentes.

Las vistas se inspeccionaron antes de implementar. No se usan directamente los
agregados porque omiten región, normalización o controles necesarios: el JOIN
de `v_champion_matchups` no comprueba equipos contrarios, y runes agrupa JSONB
incluyendo anotaciones de rendimiento ajenas a la configuración. No se cambia
ninguna vista ni se ejecuta DDL.

- **Runas:** clave JSONB explícita de ramas, keystone, selecciones numéricas
  ordenadas y fragmentos con su posición original. Se ignoran var1/var2/var3 de
  rendimiento. No se fusionan keystones, ramas o fragmentos distintos. Se excluyen
  selecciones malformadas; las observaciones excluidas se reflejan en cobertura.
  Campos de identidad ausentes se muestran desconocidos. Orden: Wilson inferior,
  Win Rate y muestra descendentes; clave canónica como desempate.
- **Objetos:** IDs positivos de hasta cinco dígitos; se deduplican dentro de cada
  participante/partida. Ceros, negativos, null y valores inválidos no cuentan.
  Metadatos de `item_catalog` por parche e ID distinguen componentes, completos,
  independientes, consumibles y trinkets; Data Dragon identifica botas cuando
  está disponible. No se deduce causalidad ni una secuencia de compra a partir
  del inventario final. Orden por Wilson inferior, Win Rate, muestra e ID.
- **Enfrentamientos:** solo el participant_id explícito de lane_opponent dentro
  del mismo Match ID, con equipos positivos diferentes, resultados opuestos y
  el mismo rol normalizado. Se excluyen aliados, enlaces ausentes, otros roles
  y referencias inválidas. La cobertura distingue estas ausencias de derrotas.
  Se presentan solo tasas observadas <50 %, ordenadas por **Wilson superior
  ascendente**, Win Rate ascendente, muestra descendente, ID y rol. Esto evita
  priorizar automáticamente una derrota aislada sobre evidencia más fuerte;
  si es la única evidencia, se muestra su muestra y su amplio intervalo. No se
  afirma que sea un counter universal.

Las coberturas cuentan observaciones válidas por sección respecto al total del
campeón; no se suman frecuencias de objetos para obtener partidas. `groups`
cuenta todos los grupos válidos antes de limitar las filas. En matchups incluye
rivales favorables/neutrales que no se muestran en la selección desfavorable.

## Contrato API

```http
GET /api/v1/champions/45/insights?role=MIDDLE&patch=16.24&queueId=400&region=la1
```

- `championId`: entero 1–99999.
- `role`: obligatorio; TOP/JUNGLE/MIDDLE/BOTTOM/UTILITY/UNKNOWN. Aliases MID,
  ADC/BOT y SUPPORT se normalizan. ALL se rechaza porque cada ficha es específica.
- `patch`: major.minor o unknown; omitido selecciona el mismo parche numérico
  más reciente que Tier List. No agrega parches silenciosamente.
- `queueId`: entero no negativo; omisión resuelve la misma cola efectiva de
  Tier List (menor ID disponible en el parche).
- `region`: plataforma; omisión incluye regiones. Se muestra el contexto efectivo.

Respuesta:

```text
context: championId, role, patch, queueId, region, generatedAt
summary: championId, championName, role, games, wins, losses,
         winRate, wilsonLower95, wilsonUpper95, tier
distinctMatches
runes/items/matchups:
  status: available | empty
  coverage: observations, totalObservations, groups, complete
  entries[]
runes.entries[]: configuration {primaryStyle, secondaryStyle, keystone,
                               selections[], statShards[]}, results
items.entries[]: itemId, kind, results
matchups.entries[]: championId, championName, role, results, lossRate
results: games, wins, losses, winRate, wilsonLower95, wilsonUpper95
```

Porcentajes en 0–100 con precisión completa; solo la web redondea a dos
decimales. Corpus vacío devuelve 200 con resumen cero y secciones vacías, sin
NaN ni datos sustitutos. Contexto inválido/desconocido/repetido: 400. DB o
configuración no disponible: 503. Timeout: 504. Cancelación del cliente se
propaga a Npgsql. No se devuelven PUUID, Riot ID, Match ID, participant_id,
JSONB completo ni campos de rendimiento innecesarios.

Una consulta parametrizada asíncrona, CommandTimeout 10 s; presupuesto 12 s,
web 15 s. Pool compartido con Tier List tanto en proveedor PostgreSql como en
el modo exclusivo de lectura. Caché local: 64 reportes máximos, TTL 120 s,
configurable con TierList:CacheSeconds y acotado 60–300. Clave por campeón, rol
normalizado, parche, cola y región; single-flight evita repeticiones simultáneas.
Datos y resumen se obtienen de un mismo statement PostgreSQL. Cachés de ficha y
lista tienen timestamps propios: una ingesta entre snapshots puede cambiar los
números hasta la siguiente expiración, sin cambiar el criterio estadístico.

## Validación y evidencia

Comandos:

```bash
python3 scripts/tier-list/verify-sql.py
python3 scripts/champion-insights/verify-sql.py
dotnet test apps/api/tests/LolAnalyzer.UnitTests -c Release
dotnet test apps/api/tests/LolAnalyzer.IntegrationTests -c Release
dotnet format LolAnalyzer.slnx --verify-no-changes --no-restore
npm --prefix apps/web test
npm --prefix apps/web run lint
npm --prefix apps/web run type-check
API_BASE_URL=http://127.0.0.1:18116 npm --prefix apps/web run build
docker compose config --quiet
git diff --check
```

Resultados locales: **247 unitarias .NET, 133 integraciones y 147 frontend
aprobadas** (2 y 10 pruebas .NET opt-in omitidas respectivamente). Lint, tipos,
build web/API, formato y diff-check pasan. El workflow incluye la base apilada
y ejecuta los fixtures SQL sobre su PostgreSQL efímero de CI.

SQL de producción validado con VALUES dentro de READ ONLY; no se guardan
fixtures en tablas reales. Prueba configuración equivalente con anotaciones
var1 distintas, selecciones reordenadas, keystones y fragmentos distintos,
objetos repetidos/vacíos, rivales aliados o de otro rol, NULL/ausencias,
región/cola/parche y exclusiones de calidad. Compara resumen con Tier List.
EXPLAIN ANALYZE real (Veigar/MIDDLE, parche 16.24, cola 400): planificación
2,825 ms y ejecución 4,175 ms en el corpus actual. No justifica índices nuevos.

El navegador usa datos reales PostgreSQL del preview de solo lectura y verifica
cada métrica contra Tier List. Navegación con Enter, enlace ≥44×44, regreso con
ALL/búsqueda/ceros y seis resoluciones: 1672×941, 1440×900, 1366×768,
1024×768, 768×1024 y 390×844. Sin overflow ni paneles superpuestos; mint y dorado
coinciden con los tokens Echo. [Desktop](captures/insights-1672.png),
[móvil](captures/insights-390.png), [acción móvil](captures/tier-list-390.png),
[matriz](captures/results.json). No sustituye una revisión manual con lector
de pantalla.

## Preview y límites operativos

**http://192.168.100.50:18115/tier-list** y
**http://192.168.100.50:18115/champions/45?role=MIDDLE&patch=16.24&queueId=400**.
API exclusivamente en 127.0.0.1:18116. Ambos puertos se comprobaron libres antes
de iniciar. Credenciales existentes recuperadas en memoria; conexión impone
`default_transaction_read_only=on`, proveedor de captura Disabled. No hay DDL,
migraciones, escrituras, ingesta ni consultas Riot para esta funcionalidad.
No se cambian 18095/18096 ni los despliegues 8080–8083.

Sin builds finales frecuentes ni secuencias de compra en esta entrega; son una
ampliación opcional posterior. El catálogo de objetos existente tiene versión
configurada y puede diferir del parche histórico: ante ausencia se conservan IDs.
Los resultados se limitan al corpus observado, pueden tener muestras pequeñas
y sesgo de selección; Wilson no elimina dependencias entre observaciones de una
partida ni garantiza resultados futuros. Retención y cuotas existentes pueden
cambiar el corpus y, por tanto, los rankings.

## SQL final

Se concatena el siguiente prefijo compartido con el statement de Insights.
Parámetros Npgsql: champion/integer, role/text, patch/text, queue/integer y
region/text; los opcionales ausentes son NULL.

### Prefijo común

```sql
WITH contexts AS MATERIALIZED (
  SELECT match_id, NULLIF(snapshot->>'patch','') AS patch,
         NULLIF(snapshot->>'queueId','')::integer AS queue_id, platform_region AS region
  FROM build_intelligence.matches m
  WHERE (expires_at IS NULL OR expires_at > now())
    AND COALESCE((to_jsonb(m)->>'is_synthetic')::boolean,false)=false
    AND m.detail_complete AND m.match_id NOT LIKE 'QA-%'
), selected_patch AS (
  SELECT CASE WHEN @patch='unknown' THEN NULL ELSE COALESCE(@patch,
    (SELECT patch FROM contexts ORDER BY string_to_array(patch,'.')::int[] DESC NULLS LAST LIMIT 1)) END AS patch
), selected_context AS (
  SELECT s.patch, COALESCE(@queue,(SELECT min(queue_id) FROM contexts c
    WHERE c.patch IS NOT DISTINCT FROM s.patch)) AS queue_id FROM selected_patch s
), observations AS MATERIALIZED (
  SELECT p.match_id,p.participant_id,p.team_id,p.lane_opponent_participant_id,p.runes,p.inventory,p.champion_id,p.won,NULLIF(p.performance->>'championName','') AS champion_name,
    CASE upper(trim(p.role)) WHEN 'MID' THEN 'MIDDLE' WHEN 'ADC' THEN 'BOTTOM'
      WHEN 'BOT' THEN 'BOTTOM' WHEN 'SUPPORT' THEN 'UTILITY'
      WHEN 'TOP' THEN 'TOP' WHEN 'JUNGLE' THEN 'JUNGLE' WHEN 'MIDDLE' THEN 'MIDDLE'
      WHEN 'BOTTOM' THEN 'BOTTOM' WHEN 'UTILITY' THEN 'UTILITY' ELSE 'UNKNOWN' END AS normalized_role
  FROM build_intelligence.participants p JOIN contexts m USING(match_id) CROSS JOIN selected_context s
  WHERE p.won IS NOT NULL AND m.patch IS NOT DISTINCT FROM s.patch
    AND m.queue_id IS NOT DISTINCT FROM s.queue_id AND (@region IS NULL OR m.region=@region)

)

```

### Agregados Champion Insights

```sql
, selected AS MATERIALIZED (
  SELECT * FROM observations WHERE champion_id=@champion AND normalized_role=@role
), rune_rows AS MATERIALIZED (
  SELECT a.won, jsonb_build_object(
    'primaryStyle',CASE WHEN runes->>'primaryStyle' ~ '^[1-9][0-9]{0,4}$' THEN (runes->>'primaryStyle')::int END,
    'secondaryStyle',CASE WHEN runes->>'secondaryStyle' ~ '^[1-9][0-9]{0,4}$' THEN (runes->>'secondaryStyle')::int END,
    'keystone',CASE WHEN runes->>'keystone' ~ '^[1-9][0-9]{0,4}$' THEN (runes->>'keystone')::int END,
    'selections',s.ids,
    'statShards',COALESCE((SELECT jsonb_agg(CASE WHEN value ~ '^[1-9][0-9]{0,4}$' THEN value::int END ORDER BY ord)
      FROM jsonb_array_elements_text(CASE WHEN jsonb_typeof(runes->'statShards')='array' THEN runes->'statShards' ELSE '[]' END) WITH ORDINALITY x(value,ord)),'[]')
  ) AS config
  FROM selected a CROSS JOIN LATERAL (
    SELECT jsonb_agg(value::int ORDER BY value::int) AS ids,count(*) AS valid
    FROM jsonb_array_elements_text(CASE WHEN jsonb_typeof(runes->'selections')='array' THEN runes->'selections' ELSE '[]' END) x(value)
    WHERE value ~ '^[1-9][0-9]{0,4}$'
  ) s WHERE s.valid>0 AND s.valid=jsonb_array_length(CASE WHEN jsonb_typeof(runes->'selections')='array' THEN runes->'selections' ELSE '[]' END)
), rune_groups AS (
  SELECT config,count(*)::int AS games,count(*) FILTER(WHERE won)::int AS wins FROM rune_rows GROUP BY config
), item_rows AS MATERIALIZED (
  SELECT a.match_id,a.participant_id,a.won,i.item_id FROM selected a CROSS JOIN LATERAL (
    SELECT DISTINCT value::int AS item_id FROM jsonb_array_elements_text(CASE WHEN jsonb_typeof(inventory)='array' THEN inventory ELSE '[]' END) x(value)
    WHERE value ~ '^[1-9][0-9]{0,4}$'
  ) i
), item_groups AS (
  SELECT i.item_id,COALESCE(max(CASE c.item_kind WHEN 'terminal_recipe_item' THEN 'completed' WHEN 'component_or_upgradeable' THEN 'component' ELSE c.item_kind END),'unknown') AS kind,count(*)::int AS games,count(*) FILTER(WHERE won)::int AS wins
  FROM item_rows i LEFT JOIN build_intelligence.item_catalog c ON c.item_id=i.item_id AND c.patch=(SELECT patch FROM selected_context)
  GROUP BY i.item_id
), matchup_rows AS MATERIALIZED (
  SELECT a.won,o.champion_id,o.champion_name,o.normalized_role AS role FROM selected a JOIN observations o
    ON o.match_id=a.match_id AND o.participant_id=a.lane_opponent_participant_id
  WHERE a.team_id>0 AND o.team_id>0 AND o.team_id<>a.team_id AND o.participant_id<>a.participant_id AND o.normalized_role=a.normalized_role AND o.won<>a.won
), matchup_groups AS (
  SELECT champion_id,COALESCE(max(champion_name),'#'||champion_id::text) AS champion_name,role,
    count(*)::int AS games,count(*) FILTER(WHERE won)::int AS wins FROM matchup_rows GROUP BY champion_id,role
)
SELECT jsonb_build_object(
  'championId',@champion,'championName',COALESCE((SELECT max(champion_name) FROM selected),'#'||@champion::text),'role',@role,
  'games',(SELECT count(*) FROM selected),'wins',(SELECT count(*) FROM selected WHERE won),
  'distinctMatches',(SELECT count(DISTINCT match_id) FROM selected),
  'patch',(SELECT patch FROM selected_context),'queueId',(SELECT queue_id FROM selected_context),'region',@region,
  'runeObservations',(SELECT count(*) FROM rune_rows),
  'itemObservations',(SELECT count(DISTINCT (match_id,participant_id)) FROM item_rows),
  'matchupObservations',(SELECT count(*) FROM matchup_rows),
  'runes',COALESCE((SELECT jsonb_agg(jsonb_build_object('configuration',config,'games',games,'wins',wins)) FROM rune_groups),'[]'),
  'items',COALESCE((SELECT jsonb_agg(jsonb_build_object('itemId',item_id,'kind',kind,'games',games,'wins',wins)) FROM item_groups),'[]'),
  'matchups',COALESCE((SELECT jsonb_agg(jsonb_build_object('championId',champion_id,'championName',champion_name,'role',role,'games',games,'wins',wins)) FROM matchup_groups),'[]')
)::text

```
