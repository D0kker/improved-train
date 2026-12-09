# F4B.4C — Cierre de integración DynamoDB Development

## Capacidad medida

El 9 de diciembre de 2026 se ejecutaron pruebas sintéticas en
`improved-train-builds-dev` (`us-east-1`, cuenta `549509005555`).
STS verificó la identidad `ImprovedTrain-DataTester`. El harness conserva
el opt-in, las guardas contra CI, el manifiesto previo a cada escritura, los
límites de solicitudes, la concurrencia máxima de dos y los plazos de operación
y limpieza. Las escrituras en AWS se espaciaron como mínimo 125 ms.

| Fase | Operación | Solicitudes | WRU tabla | WRU GSI | RRU tabla | RRU GSI | Latencia promedio / máxima, ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| A. Ingesta | PutItem exitoso | 111 | 111 | 10 | — | — | 84,4 / 396,3 |
| B. Consulta histórica | Query GSI | 1 | — | — | 0 | 1 | 108,5 / 108,5 |
| C. Repetición idempotente | PutItem condicional rechazado | 111 | ? | ? | ? | ? | 81,1 / 83,9 |
| D. Completar parcial | PutItem exitoso | 11 | 11 | 10 | — | — | 81,7 / 82,4 |
| D. Completar parcial | PutItem condicional rechazado | 100 | ? | ? | ? | ? | 81,2 / 99,9 |
| E. Limpieza | DeleteItem | 111 | 111 | 10 | — | — | 81,0 / 87,4 |
| E. Verificación por clave | GetItem consistente | 111 | — | — | 111 | 0 | 79,7 / 86,8 |
| E. Convergencia | Query GSI | 1 | — | — | 0 | 0,5 | 80,9 / 80,9 |

Total de la referencia: 557 solicitudes DynamoDB instrumentadas, 263 WRU y
112,5 RRU observadas (incluye limpieza). Los 211 rechazos condicionales fueron
esperados. Su capacidad quedó desconocida. En esta ejecución hubo cero
throttles observados, cero reintentos del repositorio y cero errores inesperados.
El SDK de DynamoDB se configuró con `MaxErrorRetry=0`; los reintentos de
repositorio se contabilizan al programar el backoff. Las sondas de consistencia
eventual figuran como solicitudes Query separadas. STS, el tráfico de
autenticación y los intentos de transporte fuera de DynamoDB quedan fuera.

El harness solicita `ReturnConsumedCapacity=INDEXES`. AWS devolvió
`CapacityUnits` por tabla e índice, sin `ReadCapacityUnits` ni
`WriteCapacityUnits` en estas respuestas. Las columnas usan el total observado
por recurso y el tipo de operación exitosa para asignar WRU o RRU. El total de
respuesta ya incluye los subtotales. `?` significa capacidad no observable y
`—` no aplica. Los rechazos condicionales pueden consumir capacidad.

## Comparación con F4A.1

La prueba original de [F4A.1](BUILD_INTELLIGENCE_HARDENING.md), repetida en
Release, reprodujo 111 registros, 111 WRU de tabla + 10 de índice, 1 RRU
estimada y 44.157 bytes. El benchmark conserva los diez participantes, los
100 eventos ITEM_PURCHASED, sus valores y su distribución, la cola y el parche.
Usa un timestamp vigente y sustituye el ID de partida, los PUUID sintéticos
y el ID de campeón por valores aislados para la ejecución en Development.
Se midieron en AWS las mismas 121 WRU y 1 RRU. El estimador de atributos calcula
52.229 bytes para esta variante, 8.072 bytes más (+18,3 %). Incluye 100 bytes
de overhead por elemento base y por proyección GSI ALL. La cifra expresa
tamaño estimado, con codificación numérica aproximada.

## Proyección mensual

Tarifa Standard on-demand de N. Virginia: USD 0,625 por millón de WRU,
USD 0,125 por millón de RRU y USD 0,25 por GB-mes a tarifa de almacenamiento
marginal. El modelo cobra todo el almacenamiento para obtener una estimación
conservadora sin créditos ni franquicia. [Catálogo regional AWS](https://pricing.us-east-1.amazonaws.com/offers/v1.0/aws/AmazonDynamoDB/current/us-east-1/index.json)
y [precios de DynamoDB](https://aws.amazon.com/dynamodb/pricing/).

El cálculo usa 30 días, 111 WRU de tabla + 10 de GSI por partida nueva,
1 RRU por consulta de referencia y 52.229 bytes estimados por partida para
30 días de retención estable. Los volúmenes de consulta son independientes.

| Partidas/día | WRU tabla / mes | WRU GSI / mes | GiB estimados | USD almacenamiento | Total USD con 100 consultas/día | Con 1.000/día | Con 10.000/día |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 100 | 333.000 | 30.000 | 0,146 | 0,0365 | 0,2637 | 0,2671 | 0,3009 |
| 500 | 1.665.000 | 150.000 | 0,730 | 0,1824 | 1,3172 | 1,3205 | 1,3543 |
| 1.000 | 3.330.000 | 300.000 | 1,459 | 0,3648 | 2,6339 | 2,6373 | 2,6711 |
| 5.000 | 16.650.000 | 1.500.000 | 7,296 | 1,8241 | 13,1682 | 13,1716 | 13,2053 |
| 10.000 | 33.300.000 | 3.000.000 | 14,593 | 3,6482 | 26,3360 | 26,3394 | 26,3732 |

A 100, 1.000 y 10.000 consultas diarias se proyectan respectivamente
3.000, 30.000 y 300.000 RRU mensuales, por USD 0,000375, 0,00375 y 0,0375.
El objetivo USD 5 corresponde a aproximadamente **1.880–1.900 partidas/día**
con estos supuestos. La proyección omite escrituras repetidas, parciales,
reintentos, limpieza manual, copias, PITR, tráfico, impuestos y otros servicios.
El tamaño real, los patrones de lectura y el retraso del borrado TTL pueden
cambiar el costo. La curva estima costo, no capacidad sostenible bajo los
límites actuales ni facturación exacta.

## Estadísticas y limpieza

La fixture espera tres observaciones elegibles, dos victorias, una derrota,
win rate 2/3 e intervalo Wilson 95 % [0,2076596008, 0,9385080553]. Las
frecuencias esperadas de objetos son 3, 2 y 1, y la combinación de runas
tiene frecuencia 3. Dos observaciones tienen timeline completo y una incompleto.
El harness verifica cada control por parche, campeón, rol y cola, una
combinación ausente, expiración lógica y paginación sin duplicados.

Cada clave escrita se borró y se comprobó con GetItem consistente. Las consultas
de convergencia usan las dimensiones sintéticas exactas del GSI y un filtro por
ID de ejecución sin excluir por TTL. El manifiesto se conserva si falla
la verificación. La recuperación con los manifiestos existentes comprueba
ausencia en la tabla por clave.

## CloudWatch y cierre

Se consultó `AWS/DynamoDB` en las ventanas UTC 07:59–08:01 y 07:59–08:03
del 9 de diciembre de 2026, con período de 60 segundos y estadístico `Sum`.
Se intentaron ConsumedReadCapacityUnits, ConsumedWriteCapacityUnits,
ReadThrottleEvents y WriteThrottleEvents con `TableName=improved-train-builds-dev`
y por separado con `GlobalSecondaryIndexName=by-build-dimension` adicional.
ConditionalCheckFailedRequests se consultó a nivel de tabla. DataTester recibió
AccessDenied para `cloudwatch:GetMetricStatistics` en las nueve consultas.
Provisioning también recibió AccessDenied en la comprobación inicial de lectura.
No se observaron datapoints. Una conciliación futura debe dejar margen de
publicación y considerar actividad concurrente y borrados TTL, porque la
ventana agrega actividad de toda la dimensión. [Dimensiones de CloudWatch para DynamoDB](https://docs.aws.amazon.com/amazondynamodb/latest/developerguide/metrics-dimensions.html).

| Ejecución AWS | Ventana UTC | Claves verificadas | Resultado |
| --- | --- | ---: | --- |
| Referencia de 100 eventos | 07:59:15–08:00:19 | 111 | 1 consulta de convergencia |
| Agregaciones | 08:00:19–08:00:29 | 17 | 5 dimensiones verificadas |
| Persistencia, repetición final | 08:01:48–08:02:17 | 60 | 2 dimensiones verificadas |

Hubo también una ejecución de persistencia aprobada entre 08:00:29 y 08:00:55
UTC, con 60 verificaciones por clave. Se repitió al añadir la verificación del
GSI a ese caso. El directorio AWS de manifiestos quedó vacío después de cada
ejecución. Los dos manifiestos de una pasada fallida del emulador pertenecen
a tablas efímeras ya retiradas y están fuera del directorio AWS.

Build Release pasó sin advertencias. La suite backend registró 138 unitarias,
58 integraciones y seis omisiones previstas. DynamoDB Local oficial aprobó
los dos casos opt-in, incluida la referencia. Las pruebas del harness cubren
la instrumentación, el límite de 150 claves, el rechazo de destinos ajenos
y la preservación del manifiesto ante errores de limpieza. La primera pasada
local detectó un filtro GSI inválido sobre una clave del índice. Tras cambiar
el filtro a `matchId`, las verificaciones Local y AWS pasaron.

**GO para cerrar F4B.4 como integración sintética.** #114 continúa como
requisito para habilitar datos reales.
