# Champion Tier List compacto

Implementación exclusivamente de presentación y filtro de lecturas para la Tier List, apilada sobre la revisión del PR #171.

## Corte estadístico

La API aplica `WilsonLower95 >= 25` a la precisión completa del límite inferior 95 % que ya calcula `BuildStatisticsEngine.Wilson`. No redondea antes de comparar y conserva los rangos de tier actuales. El mismo `TierListReport.Champions` alimenta tabla y grilla; filtrar o cambiar vista no recalcula estadísticas en el navegador. `DistinctMatches` conserva las partidas del contexto, independiente del conteo de combinaciones campeón–rol. `HiddenBelowWilsonCutEntries` y `VisibleEntries` cubren, junto con el total, las entradas evaluadas. `HiddenZeroWinEntries` se mantiene como conteo auxiliar y no gobierna el corte.

Una entrada que supera 25 % no implica que tenga una muestra grande. Wilson y Win Rate observado se etiquetan por separado. No se modifican observaciones persistidas, tasas ni tiers.

## Vistas y navegación

La tabla compacta es inicial. La grilla agrupa las mismas entradas por los tiers existentes. La ordenación por ranking conserva el orden API; campeones, rol, tier, Win Rate, Wilson y partidas pueden ordenarse en ambas vistas. Filtros, búsqueda, vista y orden se reflejan en URL y se conservan al abrir Champion Insights y regresar. El selector de rol se construye con `availableRoles` de las observaciones del mismo parche, cola y región. Si no hay roles de línea, se oculta y se vuelve a `ALL` al cambiar contexto.

## Colas verificadas

- Queue 480 está descrita como “Swiftplay Games” en el [catálogo oficial de Riot](https://static.developer.riotgames.com/docs/lol/queues.json); UI usa “Swiftplay” en ES/EN/PT-BR.
- Queue 710 no aparece en ese catálogo. PostgreSQL contiene una sola observación (`CLASSIC`, map 11, game version `16.22.834.8910`, `la1`). Estos campos no identifican la cola. Se conserva “Cola 710” / “Queue 710” / “Fila 710”; el ID y la partida no se alteran.

Snapshot de partidas por queueId en PostgreSQL (lectura, 2026-12-20): 400: 287; 420: 851; 440: 309; 450: 31; 480: 31; 710: 1. El corpus puede crecer con la captura activa.

## Validación SQL independiente

Contexto existente de 8080: patch `16.24`, queue `420`, región `la1`, todos los roles. Se aplicaron los mismos filtros de vigencia, partida real, detail completo, resultado no nulo y exclusión QA; luego se agregaron wins/games por campeón–rol y se evaluó la fórmula Wilson 95 % con `z=1.959963984540054`:

```sql
100 * (p + z²/(2n) - z * sqrt(p*(1-p)/n + z²/(4n²))) / (1 + z²/n)
```

Resultado independiente: 445 combinaciones, 701 partidas del contexto, 169 límites Wilson ≥25 %, 276 <25 %. Coincide con la respuesta previa de la API en total y partidas; previo al corte había 362 filas visibles por el criterio antiguo `wins > 0` y 83 sin victorias.

## Pendiente

No se ofrece diferencia respecto al parche anterior hasta validar cobertura comparable para cada combinación de campeón, rol, cola y región. No se agregan datos externos ni llamadas a Riot.
