# ECHO-CHAMPION-ITEMS-02

Champion Insights reemplaza la lista mezclada por inicio de partida (2), botas
compradas (2), trinkets usados (3) y objetos completos finales (8). Datos reales
de PostgreSQL, sin nuevas llamadas a Riot ni dependencias. Las estadísticas de
resumen, runas, matchups y Tier List no cambian.

Base: `086d2e3487da79d1f9f651be8f4186efd4ade4b3`, HEAD confirmado de #160,
abierto y apilado sobre #159. Nueva rama `feature/echo-champion-items-02` y PR
apilado sobre `feature/echo-champion-insights-01`. Sin merge ni despliegue compartido.

## Arquitectura y fuentes

[Decisiones previas a implementación](DECISIONS.md).
[SQL final parametrizado](query.sql).

- Infrastructure: una consulta comparte el contexto normalizado, materializa
  observaciones y catálogo del parche, agrupa frames y eventos por participante.
  Proyecta eventos iniciales y conjuntos de IDs; no hay consultas por objeto.
- Application: `ChampionEquipmentStatistics` clasifica y agrega. Reutiliza
  `TimelinePurchaseProcessor.Reconstruct` y `BuildStatisticsEngine.Wilson`.
- API: DTOs aditivos, mismo pool, async/cancelación, timeout SQL10s y endpoint12s,
  caché acotada64 contextos y TTL120s configurable existente. `items` antiguo
  permanece por compatibilidad, pero ya no se presenta en la UI.
- Web: componente `ChampionEquipment`, Card/SectionHeader/estados Echo, métricas
  mint/dorado, sprites/nombres localizados de la **versión efectiva** del catálogo.
  Fallback a IDs sin perder estadísticas. ES/EN/PT-BR completos.

No se crean tablas, índices, vistas ni migraciones. No se devuelve el JSONB de
observaciones, identidades de jugadores, Match ID ni eventos internos.

## Contrato HTTP

`GET /api/v1/champions/{championId}/insights?role=MIDDLE&patch=16.24&queueId=420&region=la1`

Filtros/validación originales conservados. Se añaden:

```ts
startingWindowSeconds: number;
startingBuilds: EquipmentSection<{
  key: string;
  items: {
    itemId: number;
    quantity: number;
    name: string;
    dataVersion: string;
  }[];
  frequencyPercent: number;
  results: Results;
}>;
boots: EquipmentSection<EquipmentItem>;
trinkets: EquipmentSection<EquipmentItem>;
finalItems: EquipmentSection<EquipmentItem>;

// EquipmentItem: itemId, name, dataVersion, stage, frequencyPercent, results.
// Results: games, wins, losses, winRate, wilsonLower95, wilsonUpper95.
// EquipmentSection: status, observationType, coverage, entries.
// coverage: totalObservations, eligibleObservations, uncoveredObservations,
//           groups, shownEntries.
```

`status`: available, empty, insufficient_timeline o catalog_unavailable.
`observationType`: initial_inventory_at_window_end, verified_purchase,
observed_usage o final_inventory. El frontend también conserva los demás paneles
ante errores localizados de catálogo/estado. Sin muestra, los trinkets muestran
0 partidas y tasas no disponibles, sin inventar un Win Rate.

`ChampionInsights:StartingWindowSeconds` configura la ventana desde cero, default
120, válida1–600s por límite de trabajo; no es un mínimo de partidas. Cambiarla
requiere reiniciar el preview/API para mantener coherencia del snapshot/caché.
No se añade un filtro URL ni se cambia el contrato de contextos.

## Ejemplo real y cobertura

Snapshot de PostgreSQL 2026-12-11: Veigar45, MIDDLE,16.24,cola420, región agregada
sin filtro (el preview visual usa la1, coincidente para este corpus).

| Sección  | Total | Elegibles | Sin cobertura | Grupos | Mostrados |
| -------- | ----: | --------: | ------------: | -----: | --------: |
| Inicio   |    70 |        57 |            13 |      7 |         2 |
| Botas    |    70 |        62 |             8 |      4 |         2 |
| Trinkets |    70 |        70 |             0 |      3 |         3 |
| Finales  |    70 |        70 |             0 |     12 |         8 |

- Sortija de Doran1056 + Poción2003×2: 24/57=42,11% de uso, 11V/13D,
  WR45,83%, Wilson inferior27,89%.
- Sortija1056 + Poción2003×1: 10/57=17,54%, 6V/4D, WR60%, Wilson31,27%.
- Botas3020: 44/62=70,97% de compra verificada, 27V/17D, WR61,36%.
- Trinkets3340/3363/3364: 68/70,9/70,5/70. Suman más de100% porque una
  partida puede contribuir a varios tipos.
- Objeto final6655: 52/70=74,29% de aparición,29V/23D,WR55,77%.

Un recálculo Python independiente de la proyección SQL coincide con la API en
las cuatro secciones: cobertura, cantidades, orden, frecuencias y Wilson.
El script `verify-equipment-parity.py` recibe los dos snapshots privados; no se
versionan datos internos. El corpus puede crecer y los ejemplos son un snapshot.

## Rendimiento

`EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)` real, consulta representativa anterior:
planning4,439ms, ejecución165,823ms,7809 shared hits,0 lecturas físicas, sin spill.
Contexto70 observaciones. Se mantiene arquitectura simple sin DDL: el plan no
justifica índices adicionales. Plan detallado en artefactos locales privados.

## Validación

- .NET restore/build Release,254 unitarias y137 integraciones aprobadas.
  PostgreSQL efímero habilitado para la suite de integración.
  Dos y siete harness opt-in omitidos; ninguna prueba llamó a Riot.
- SQL exacto contra VALUES dentro de `BEGIN READ ONLY`: filtros y corpus,
  pociones, undo, ventana, botas cambiadas, trinkets, inventarios duplicados,
  ausencia de timeline y catálogo. Incluido en CI con PostgreSQL efímero.
- Pruebas Application: ventas/destrucción/transformación, undo de venta,
  ventana configurable, IDs desconocidos, inventarios malformados, denominadores,
  ceros, límites2/2/3/8, popularidad antes que WR y Wilson compartido.
- Contrato HTTP, privacidad, caché por contexto y fallos/cancelación cubiertos.
- Frontend153 pruebas, lint, type-check y build aprobados.
- Formato .NET y Prettier de archivos cambiados correctos. El check Prettier
  global detecta nueve archivos preexistentes no modificados (ver VALIDATION.md).
- Seis viewports:1672×941,1440×900,1366×768,1024×768,768×1024,390×844;
  sin overflow/solapamiento, enlaces≥44px, teclado, regreso con filtros, iconos
  localizados y mint/dorado comprobados. [Resultados](captures/results.json).

[Desktop](captures/items-1440.png) · [Móvil](captures/items-390.png).

## Preview aislado

[Veigar](http://192.168.100.50:18135/champions/45?role=MIDDLE&patch=16.24&queueId=420&region=la1).
Web18135 y API loopback18136, libres antes de iniciar. Pool con
`default_transaction_read_only=on`, proveedor de captura deshabilitado y sin
clave Riot. Ningún servicio8080–8083 ni los previews anteriores se reinició.
No se tocaron datos, volúmenes, secretos ni configuración de captura.

## Limitaciones honestas

- El inventario inicial es el estado reconstruible al segundo120, no el instante
  exacto de abandonar la base. Consumibles retirados en la ventana salen del
  estado; compras fuera de ella no se incluyen. No todas las partidas tienen
  cobertura suficiente. Frames y eventos completos son necesarios.
- Botas gratuitas/otorgadas por misiones no se presentan como compras. Grafo
  validado desde1001; mejoras sin tag Boots directo heredan la relación de receta.
- Trinkets mide uso observado en eventos o inventario, incluidos gratuitos;
  cambios sin ninguna evidencia no pueden recuperarse. Sus porcentajes no son
  una distribución exclusiva y no tienen que sumar100%.
- El catálogo PostgreSQL no diferencia todos los standalone/componentes mejorables
  que podrían ser objetos completos. Para evitar inventar una clasificación,
  finales incluye solo `terminal_recipe_item`; puede omitir completos legítimos
  ambiguos. Enriquecer taxonomía con metadatos persistidos sería otra historia,
  sin crear ahora un esquema o dependencias nuevas. Se delimita también en UI.
- Cobertura significa disponibilidad de la fuente definida, no certeza estadística
  ni superioridad causal. No hay mínimo obligatorio de muestra.

## Coordinación de entrega con otras historias

8082 incorpora también DATA-SEEDER-02 (#161), que permite cuota0. Este PR se
apila sobre el HEAD validado de Champion Insights #160 y no cambia esa otra
historia. Antes de un futuro despliegue compartido hay que integrar ambas líneas
compatibles: desplegar la rama de objetos sola sobre la configuración cuota0
actual reintroduciría el validador antiguo de PostgreSQL. No se ha desplegado
esta rama en 8082 ni se ha alterado #161.
