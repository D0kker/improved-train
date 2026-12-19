# ECHO-CHAMPION-SKILL-ORDER-01

Champion Insights incorpora el orden histórico de aprendizaje después de las
runas y antes de Equipment. Se retira el pie de partidas/victorias/derrotas de
las tres tarjetas de runas, conservando sus métricas y tooltips. Rama basada en
`ad41ec1` (#165), que incluye `8c9188e` (#164). 8080 sigue ejecutando `ad41ec1`.

## Arquitectura

Next.js → GET tipado .NET de Champion Insights → caché existente (64 entradas,
TTL 60–300 s, gate de concurrencia) → pool Npgsql → PostgreSQL.
Se reutilizan `ChampionObservationSql` y la única consulta parametrizada de
Insights. Se agrega una agrupación estrecha de SKILL_LEVEL_UP por partida y
participante antes de retirar las identidades internas. No hay consultas N+1,
lectura de timelines completos, migraciones, nuevas dependencias ni llamadas a
Riot para calcular la sección. Tier List, Equipment, Matchups y estadísticas de
runas no cambian.

- [Consulta final](query.sql), generada desde las constantes de producción.
- [SQL independiente de auditoría](../../../scripts/champion-insights/skill-order-reference.sql).
- [Resultados SQL/API](sql-api-parity.json).
- [Planes y tiempos](plans.json); EXPLAIN ANALYZE/BUFFERS en transacción de solo
  lectura, timeout 30 s, sin bloqueos de escritura. Usan
  `ix_events_participant_order`, `participants_pkey`, `matches_pkey`,
  `participant_frames_pkey` e `item_catalog_pkey`. Tiempos medidos: 292,0 ms Lux,
  274,6 ms Veigar y 152,9 ms Yunara. Los planes íntegros quedan en el runtime
  fuera de Git.

## Evidencia de datos reales

Auditoría del 2026-12-18, con PostgreSQL en modo de solo lectura. El corpus
puede cambiar por la captura existente, que no se modifica.

- 1.369 partidas almacenadas; 1.287 con `timeline_complete`.
- 201.515 eventos SKILL_LEVEL_UP: 200.710 NORMAL y 805 EVOLVE.
- Todos conservan `details.sourceOrder`; en esta auditoría `event_id` coincide
  con SourceOrder y no hay discordancias de participantId. El código usa
  SourceOrder explícitamente porque la persistencia puede remapear event_id.
- Slots NORMAL: 1=62.211, 2=52.699, 3=53.628 y 4=32.172. Se corresponden con
  Q/W/E/R en los perfiles verificados; EVOLVE nunca consume un punto normal.
- Nivel final persistido en `participants.performance.performance.championLevel`.
  No se deduce del último frame muestreado.

Contexto 16.24 / cola 420 / la1, con los filtros de calidad de Insights:

| Campeón/rol   | Observaciones | Timeline completo | Secuencias válidas | Llegaron a 18 con 18 puntos |
| ------------- | ------------: | ----------------: | -----------------: | --------------------------: |
| Lux UTILITY   |            93 |                89 |                 81 |                           6 |
| Lux MIDDLE    |            34 |                29 |                 27 |                           7 |
| Veigar MIDDLE |            87 |                77 |                 72 |                          27 |
| Yunara BOTTOM |            39 |                37 |                 34 |                           4 |

No se interpretan timelines ausentes/incompletos ni puntos sin gastar como
configuraciones alternativas. Se excluyen de la reconstrucción y se auditan.
No se necesita información adicional de persistencia para estos perfiles.
Para otros campeones hacen falta perfiles de rangos y mecánicas verificados;
para asignar el nivel exacto a cada aprendizaje harían falta eventos/cotas
fiables de nivel del campeón en ese instante, que aquí no se atribuyen.

## Reconstrucción y selección

1. Mismo campeón, rol normalizado, parche, cola, región, TTL y exclusiones de
   calidad/QA/sintéticos que el resto de Insights.
2. Orden por timestamp y SourceOrder; event_id identifica copias almacenadas.
   Se colapsan duplicados idénticos por identidad de evento/origen. Conflictos,
   procedencia ausente o tipos desconocidos invalidan la observación.
3. Solo NORMAL incrementa el rango de Q/W/E/R; EVOLVE no se cuenta como punto.
   Se exige timeline completo y número de puntos NORMAL igual al nivel final.
   Puntos pendientes y eventos perdidos no se pueden distinguir de forma fiable,
   por lo que ambos se excluyen, no se rellenan. Una partida corta con todos
   sus puntos observados sí participa.
4. Los perfiles son explícitos: Lux 99, Veigar 45 y Yunara 804 en parche 16.24.
   Data Dragon oficial 16.24.1 confirma rangos 5/5/5/3. No se aplica ese reparto
   universalmente. Otros campeones/parches devuelven `insufficient_data`,
   incluidos casos no verificados con habilidades automáticas, transformaciones
   o puntos adicionales. Se validan límites finales de rangos, sin asumir el
   nivel del campeón al gastar cada punto.
5. Se escoge la secuencia completa modal si su configuración tiene al menos
   dos observaciones. No se ordena por victorias ni se construye una moda por
   columna. Los empates usan el orden lexicográfico estable de los slots.
6. Si no hay una configuración completa repetida, se busca el prefijo real más
   largo (17→1) con al menos dos observaciones. La comparación en una posición
   h incluye exclusivamente secuencias válidas con al menos h puntos. Las
   partidas que terminan antes no cuentan como diferencias ni como sufijos.
7. Win Rate = victorias entre quienes coinciden con esa configuración / número
   de coincidencias ×100. Pick Rate = coincidencias / observaciones válidas que
   alcanzaron h ×100. Ambos se refieren a la misma configuración. El Pick Rate
   es **condicional al horizonte**, no popularidad sobre todas las partidas.
8. Prioridad = orden de las posiciones donde cada habilidad básica alcanza su
   rango máximo observado. R se excluye. Si el prefijo no contiene los tres
   máximos, la prioridad queda vacía y se muestra un guion; no se inventa una
   prioridad completa a partir del desbloqueo inicial.

El soporte mínimo de dos es una regla de presentación, no una garantía de
representatividad. La selección del horizonte y la supervivencia hasta nivel
18 pueden sesgar la muestra. No es una recomendación universal ni causal.

La matriz muestra **posiciones de aprendizaje**, no niveles del campeón.
`championLevel` es null. La posición n puede corresponder a un punto gastado
más tarde si el jugador lo guardó. Los sufijos no observados quedan vacíos y
la vista identifica la secuencia parcial. Los rangos en tooltips sí se obtienen
contando los puntos previos de cada habilidad.

Ejemplos reales auditados:

| Contexto      | Selección     | Coincidencias / comparables | Win Rate | Pick Rate | Prioridad   |
| ------------- | ------------- | --------------------------- | -------- | --------- | ----------- |
| Lux UTILITY   | Prefijo de 17 | 4 / 13                      | 25,00%   | 30,77%    | No completa |
| Lux MIDDLE    | Completa      | 3 / 7                       | 66,67%   | 42,86%    | E > Q > W   |
| Veigar MIDDLE | Completa      | 16 / 27                     | 75,00%   | 59,26%    | Q > W > E   |
| Yunara BOTTOM | Prefijo de 17 | 2 / 5                       | 100,00%  | 40,00%    | No completa |

## Contrato aditivo

`skillOrder` conserva el contrato anterior y no expone PUUID, Riot ID, nombres
ni identificadores individuales de partidas:

```json
{
  "status": "partial",
  "priority": [],
  "sequence": [
    { "position": 1, "championLevel": null, "ability": "E", "rank": 1 }
  ],
  "winRate": 25.0,
  "pickRate": 30.76923076923077,
  "eligibleObservations": 13,
  "observations": 4,
  "wins": 1,
  "coverage": {
    "totalObservations": 93,
    "timelineObservations": 89,
    "validObservations": 81,
    "completeObservations": 6,
    "excludedObservations": 12
  },
  "isComplete": false,
  "axis": "learningPosition",
  "selection": "observedPrefix",
  "prefixLength": 17
}
```

El ejemplo abrevia sequence; el payload completo está en el resultado de
paridad. Estados: available, partial, insufficient_data; la UI también soporta
error y fallo HTTP. Porcentajes null cuando no hay denominador elegible.
Las muestras y cobertura se mantienen para auditoría y no se muestran en la
vista principal. Los consumidores anteriores pueden ignorar la propiedad;
la web nueva maneja una API anterior sin skillOrder como datos insuficientes.

## Preview privado de worker-1

<http://192.168.100.50:18145/champions/99?role=UTILITY&patch=16.24&queueId=420>

API de diagnóstico en loopback 18146; web solo LAN 18145. Usa PostgreSQL
existente mediante pool de ocho conexiones, con
`default_transaction_read_only=on`. La opción `ReadOnly` impide registrar
migraciones/retención y rechaza AutoCapture. No se monta ni configura una clave
Riot. Las credenciales se obtienen del runtime existente en memoria y el archivo
PostgreSQL existente se monta read-only; no se copian a Git ni logs.

Plantilla: `infrastructure/compose/skill-order-preview.json`.
Arranque: `python3 scripts/champion-insights/start-skill-order-preview.py`
(opcionalmente recibe las etiquetas de imagen API y web). Requiere las
imágenes construidas y acceso al Docker local de worker-1. El comportamiento
normal de los demás ambientes conserva sus valores predeterminados.

8080, PostgreSQL compartido, crawler, checkpoints, cola durable y otros
ambientes permanecen intactos. Sin merge ni despliegue en 8080.

Construcción reproducible (arquitectura disponible del host):

```sh
docker build --target runtime -t echo-skill-order-api:validation -f infrastructure/docker/api.Dockerfile .
docker build --build-arg API_BASE_URL=http://skill-api:8080 -t echo-skill-order-web:validation -f apps/web/Dockerfile apps/web
python3 scripts/champion-insights/start-skill-order-preview.py
```

## Validación y capturas

- Backend: restore/build Release, 277 unitarias y 153 integraciones aprobadas;
  9 pruebas externas/benchmarks opt-in omitidas. PostgreSQL de pruebas aislado
  con almacenamiento temporal en memoria, sin crear/eliminar volúmenes de datos.
- Frontend: lint, tipos, 170 pruebas y build Next aprobados.
- `dotnet format --verify-no-changes`, Prettier de archivos editados, Compose
  config y diff-check aprobados. Format-check web global conserva los nueve
  archivos preexistentes con formato pendiente, ajenos a esta mejora.
- Pruebas del algoritmo: completas/parciales, duplicados, SourceOrder con
  timestamps iguales, evoluciones, puntos guardados, perfiles especiales,
  datos ausentes, privacidad y denominadores. PostgreSQL prueba el SQL de
  producción con CTEs sintéticos y comprueba el modo de sesión read-only.
- Paridad con SQL independiente y regresión de summary/runas/Equipment/Matchups
  aprobadas para los cuatro contextos de la tabla.
- Chromium: ocho resoluciones requeridas para cuatro contextos ES, más EN y
  PT-BR de Lux UTILITY: 48 combinaciones. Matriz 4×18, iconos oficiales,
  tooltips con teclado/puntero/toque, sufijos vacíos, columna fija y scroll local,
  sin overflow horizontal de página. [Medidas](visual-results.json).
- CI: consultar el check del SHA final en el Draft PR; pruebas con Riot simulado.

| Vista                        | Captura                                        |
| ---------------------------- | ---------------------------------------------- |
| Lux support, desktop parcial | [1440×900](captures/skill-99-UTILITY-1440.png) |
| Lux support, móvil parcial   | [390×844](captures/skill-99-UTILITY-390.png)   |
| Veigar mid, desktop completo | [1440×900](captures/skill-45-MIDDLE-1440.png)  |
| Yunara ADC, móvil parcial    | [390×844](captures/skill-804-BOTTOM-390.png)   |
| Página completa desktop      | [1440×900](captures/page-99-UTILITY-1440.png)  |
| Página completa móvil        | [390×844](captures/page-99-UTILITY-390.png)    |

Reproducción visual con Playwright instalado como herramienta externa:

```sh
SKILL_PREVIEW=http://192.168.100.50:18145 \
PLAYWRIGHT_MODULE=/ruta/a/playwright/index.mjs \
node scripts/champion-insights/capture-skill-order.mjs /ruta/a/evidencia
```

Fuentes oficiales revisadas: [Data Dragon](https://developer.riotgames.com/docs/lol#data-dragon),
[Lux](https://ddragon.leagueoflegends.com/cdn/16.24.1/data/en_US/champion/Lux.json),
[Veigar](https://ddragon.leagueoflegends.com/cdn/16.24.1/data/en_US/champion/Veigar.json),
[Yunara](https://ddragon.leagueoflegends.com/cdn/16.24.1/data/en_US/champion/Yunara.json).
