# ECHO CHAMPION INTELLIGENCE 02 · PR 3

Base 97f3dec4e345d19c5ee3093032a84952e08c07ab, PR #168.
[Referencia funcional](https://www.metasrc.com/lol/champions/yunara/build).

## Reglas

El replay conserva el orden del ledger por timestamp y event_id. El Core Build
mantiene su definición de tres objetos finales coexistentes, sin botas. Para la
grilla de posiciones cuenta el historial de compras efectivas de terminales de
receta y botas terminadas. Las botas básicas quedan fuera. Las ventas no borran
posiciones y una recompra efectiva obtiene la siguiente posición. Una mejora
automática no añade posición, y una receta de botas que consume las botas
terminadas en el mismo timestamp conserva la posición de la compra anterior.
Los objetos de misión entregados como transformaciones, consumibles, trinkets,
componentes y compras revertidas quedan fuera de la grilla. Los objetos
especiales necesitan una compra terminal verificable para contar. En caso de
inventario ambiguo se excluye el participante del análisis de equipo completo.

Cada columna incluye a todos los participantes que alcanzaron esa posición
en el denominador, antes de aplicar el umbral configurable (3 por defecto)
y el límite visible de cuatro alternativas. Los desempates usan Wilson
inferior 95% y luego ID ascendente. P25, mediana y P75 se interpolan en segundos.
Una posición sin soporte muestra un estado compacto. Si las tres carecen de
soporte se conserva la lista anterior. El Win Rate tardío es descriptivo.

Los elixires tradicionales se validan por ID, nombre canónico y tipo consumible
en el catálogo del parche. La disponibilidad para el corte viene de compras
verificadas de esa cola, no del inventario final. Se exige timeline completo
y marca explícita del ledger de que la compra no se revirtió. Solo cuenta la
primera adquisición de cada tipo por participante. El denominador incluye a
quienes compraron por lo menos un elixir. Los porcentajes pueden sumar más de
100% cuando una persona compra varios tipos.

## Contrato

El GET existente de Champion Insights agrega `situationalItemsBySlot[]`
(posición, estado, cobertura y opciones) y `elixirs` (estado, cobertura y
opciones). Cada opción tiene identificador de catálogo, versión, porcentaje,
`results` con frecuencia y Wilson, y `acquisitionTiming` con mediana, P25 y
P75. Se proyecta una marca de compra verificada en la lectura existente de
eventos. El motor agrega las posiciones, elixires, core y ruta a partir de los
mismos datos intermedios; no se envía el timeline. Los tooltips usan el catálogo
localizado existente y mantienen su interacción de mouse, teclado y toque.

## Auditoría

Corte 16.24, cola 420, LA1. Cada celda de posición expresa participantes
elegibles / alternativas publicables. El umbral se mantuvo en tres después
de comprobar que Yunara tiene soporte en la cuarta posición y que la cola
tardía de Garen dispersa ocho observaciones en ocho objetos distintos.

| Campeón | Cuarta | Quinta | Sexta | Compradores de elixires / tipos publicables |
|---|---:|---:|---:|---:|
| Yunara ADC | 10 / 1 | 4 / 0 | 3 / 0 | 3 / 1 |
| Lux Support | 38 / 4 | 12 / 1 | 2 / 0 | 6 / 1 |
| Veigar Mid | 42 / 4 | 23 / 4 | 11 / 2 | 6 / 1 |
| Garen Top | 31 / 3 | 20 / 2 | 8 / 0 | 7 / 2 |
| Lee Sin Jungle | 25 / 2 | 12 / 2 | 4 / 0 | 4 / 1 |

[SQL independiente de elixires](../../scripts/champion-insights/verify-pr3-elixirs.sql)
confirmó usuarios elegibles, frecuencia, victorias y mediana para cada par
campeón/elixir de este corte. Garen tiene 4 observaciones de Hierro y 5 de Ira
entre 7 compradores. El motor de posiciones se verifica con fixtures de
botas, ventas, recompra, mejoras, reversión y denominadores separados.

## Rendimiento

Treinta EXPLAIN ANALYZE BUFFERS intercalados por versión en PostgreSQL de
solo lectura. Yunara ADC 16.24, cola 420, LA1. Comparación con el baseline
remedido; la referencia histórica de PR 2 fue 174,09 ms de mediana y
194,51 ms de P95.

| Métrica | PR 2 remedido | PR 3 |
|---|---:|---:|
| Mediana SQL | 204,06 ms | 199,11 ms |
| P95 SQL | 295,29 ms | 227,63 ms |
| Bloques en caché / leídos (mediana) | 7777 / 0 | 7777 / 0 |
| Filas acumuladas por nodo × ciclos (mediana aproximada) | 295141 | 295141 |

La mediana bajó 2,4% frente al baseline contemporáneo. El P95 muestra variación
de carga del servidor compartido y no prueba una mejora sostenida del plan.

Se midieron 30 arranques intercalados por versión para la primera petición
HTTP, y una petición caliente inmediatamente posterior a cada arranque.
PostgreSQL mantuvo calientes sus buffers. En ambos casos se usaron
contenedores de benchmark independientes del preview.

| HTTP local | PR 2 mediana / P95 | PR 3 mediana / P95 |
|---|---:|---:|
| Caché de aplicación fría | 616,71 / 945,55 ms | 634,12 / 947,04 ms |
| Caché de aplicación caliente | 3,52 / 6,07 ms | 3,51 / 9,97 ms |

La mediana fría subió 2,8%. La mediana caliente quedó por debajo de 5 ms,
pero el P95 caliente aumentó 3,90 ms en esta serie. La medición fría
incluye inicialización de Npgsql y JIT, además de consulta y aplicación.

Microbenchmark .NET sobre el mismo corte, con las proyecciones de cada
versión deserializadas de antemano. Cien observaciones medidas por versión
después de 50 iteraciones de calentamiento. Se instrumentó una copia del
motor fuera de producción.

| Etapa | PR 2 mediana / P95 | PR 3 mediana / P95 |
|---|---:|---:|
| Reconstrucción | 2,694 / 8,136 ms | 2,226 / 7,306 ms |
| Agregación y DTO de compras | 0,408 / 1,051 ms | 0,512 / 1,424 ms |
| Cálculo de la ficha completa | 5,405 / 11,339 ms | 4,341 / 11,198 ms |
| Serialización de la ficha | 0,348 / 0,565 ms | 0,307 / 0,506 ms |
| Bytes asignados por el motor | 2.459.712 / 2.460.096 | 1.849.680 / 1.850.064 |

La agregación adicional costó 0,104 ms de mediana. Eliminar la reconstrucción
redundante que materializaba inventario por evento redujo en 24,8% las
asignaciones del motor en esta muestra. El JSON pasó de 11.461 a 12.843 bytes
en el microbenchmark.
