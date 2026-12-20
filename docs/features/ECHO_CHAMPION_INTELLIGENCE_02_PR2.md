# ECHO CHAMPION INTELLIGENCE 02 · PR 2

Base 187e038278097f62add60289e4749409b4c843db (#167).
Referencia funcional: [METAsrc](https://www.metasrc.com/lol/champions/yunara/build).
La fuente estadística es PostgreSQL local.

## Replay y metodología

La consulta consolidada agrega por partida y participante los seis tipos de
eventos de objetos. Solo agrega al motor de compras eventos de timelines completos.
El orden usa timestamp y event_id, como el ledger 005. El replay reutiliza
TimelinePurchaseProcessor para validar inventario y vincular compras revertidas.
Sigue cada ocurrencia por separado. Una mejora automática de un objeto final
conserva su identidad y tiempo de compra, pero actualiza el ID físico para
ventas posteriores. Las destrucciones sin una compra previa de objetos que
no son finales no se consideran evidencia de compra. Las reversiones de
recetas que no pueden atribuirse con certeza excluyen la observación.

Al cerrar cada timestamp, la secuencia son los primeros tres finales por
orden de adquisición que siguen presentes. Una venta anterior a ese punto
elimina la ocurrencia, y una recompra adquiere un nuevo timestamp. Se usan
terminales de receta, sin descendientes de botas según catálogo. Los
componentes se muestran únicamente cuando un evento de destrucción de una
compra previa coincide con una receta candidata única en el mismo timestamp
y el orden de componentes coincide entre las observaciones de la tarjeta.

Pick Rate usa como denominador a todos los participantes con un trío
verificable. Win Rate y tiempos usan la cohorte de la secuencia. Los
percentiles se interpolan en segundos. El orden de clasificación es
frecuencia, límite inferior Wilson 95%, Win Rate e IDs ascendentes.
El mínimo se configura con `ChampionInsights:MinimumBuildSamples` y es 3
por defecto. El agregado sigue usando la caché, pool y cancelación de
Champion Insights. Las compras posteriores requieren un prefijo histórico
común, con el mismo mínimo por extensión. Cuando el prefijo con botas u
objeto inicial no tiene soporte, se muestra el trío comprobado.

## API y SQL

`GET /api/v1/champions/{championId}/insights` mantiene sus filtros y agrega
`purchaseBuild` con `status`, `coverage`, `coreBuild` y `purchaseOrder`.
El core contiene `items`, `games`, `pickRate`, `winRate` y
`wilsonLower95`. Los objetos contienen ID, nombre, versión,
`acquisitionTiming` (mediana, P25 y P75 en segundos) y
`purchaseComponents`. El catálogo web aporta precio total y de combinación.
No se calcula oro gastado sin datos de la transacción.

Consulta final: [PostgreSqlChampionInsightsDataSource.Sql](../../apps/api/src/LolAnalyzer.Infrastructure/Champions/PostgreSqlChampionInsightsDataSource.cs).
Los eventos se agregan en la misma lectura que el equipamiento previo y no
se exponen en HTTP. No se aplicó DDL. Se prefirió una consulta consolidada
porque reutiliza el join de eventos existente y evita otra lectura y caché.

## Auditoría real

Parche 16.24, cola 420, región LA1. Un registro por participante.

| Campeón y rol | Observaciones | Tríos verificables | Configuraciones | Soporte del core |
|---|---:|---:|---:|---:|
| Yunara ADC | 39 | 10 | 6 | 3 |
| Lux Support | 93 | 38 | 25 | 5 |
| Veigar Mid | 87 | 36 | 21 | 11 |
| Garen Top | 63 | 31 | 24 | 5 |
| Lee Sin Jungle | 48 | 25 | 17 | 6 |

El umbral 3 evita secuencias de una o dos observaciones en el corpus
disponible. La cobertura puede variar por parche, rol y región.

## Rendimiento SQL

Yunara ADC, 16.24, 420, LA1. Treinta ejecuciones intercaladas por versión
en transacciones de solo lectura con EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON).
La caché de PostgreSQL estaba caliente en ambas series.

| | PR 1 | PR 2 |
|---|---:|---:|
| Mediana SQL | 155.611 ms | 174.089 ms |
| P95 SQL | 172.384 ms | 194.511 ms |
| Bloques compartidos en caché (mediana) | 7777 | 7777 |
| Bloques leídos (mediana) | 0 | 0 |
| Filas acumuladas de los nodos (mediana aproximada) | 295141 | 295141 |

La referencia histórica de PR 1 fue 150.7 ms. Las filas acumuladas suman
filas por ciclo en cada nodo y no representan participantes únicos.

Latencia HTTP local sobre el mismo contexto con PG caliente. Para medir caché
de aplicación fría se reinició cada contenedor de prueba entre cinco
peticiones y se esperó a que su health check respondiera. Después de cada
petición fría se midieron seis peticiones calientes.

| | PR 1 | PR 2 |
|---|---:|---:|
| HTTP frío, mediana | 501.15 ms | 586.70 ms |
| HTTP caliente, mediana | 1.62 ms | 1.64 ms |
| HTTP caliente, P95 | 3.26 ms | 3.47 ms |

Los tiempos fríos incluyen inicialización de proceso y conexión. No se
vació la caché de PostgreSQL compartido.

Un corte exploratorio de 15 rondas comparó el coste de una proyección
independiente de eventos, sin reconstrucción ni catálogo. Medianas de SQL:
157.20 ms para la ficha base, 32.41 ms para la consulta adicional y
175.20 ms para la consulta consolidada. La proyección adicional vuelve
a consultar 7028 bloques en caché. Una carga diferida podría conservar la
latencia inicial de la ficha, pero añadiría otra lectura y otra espera
para mostrar el build. Con esta muestra se mantuvo la lectura consolidada.
