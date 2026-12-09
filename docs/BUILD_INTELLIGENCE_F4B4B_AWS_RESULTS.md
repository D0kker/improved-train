# F4B.4B — ejecución sintética en DynamoDB Development

Resultado histórico actualizado por [el cierre F4B.4C](BUILD_INTELLIGENCE_F4B4C_RESULTS.md).

Fecha: 2026-12-09. Rama `feature/build-intel-dynamodb`; harness en commit
`23150566fdb79a1f7a34664660091386a693d32c`. Solo se usó la identidad SSO
`ImprovedTrain-DataTester`, cuenta `549509005555`, región `us-east-1` y tabla
`improved-train-builds-dev`. STS confirmó la cuenta y el rol antes de ejecutar;
el harness repitió esa comprobación.

## Resultado

Una ejecución del escenario opt-in pasó en 18 segundos. Sus aserciones abarcan
persistencia con diez participantes y timeline, lectura de runas/hechizos/objetos,
idempotencia, concurrencia de dos operaciones, actualización de registros
incompletos, consultas GSI paginadas, segmentación por parche y exclusión
lógica de registros expirados. Los datos y las claves eran sintéticos.

El escenario registró las claves antes de escribir. La limpieza secuencial
ejecutó DeleteItem y GetItem consistente para cada clave del manifiesto; el test
solo pasó tras comprobar su ausencia. El directorio del manifiesto quedó vacío.
Antes de escribir se comprobó el permiso de limpieza con un DeleteItem
condicionado a la ausencia de una clave sintética inexistente; después se
comprobó la ausencia de esa clave mediante GetItem consistente. No se utilizó
Scan. No se eliminaron registros de terceros.

## Capacidad, latencia y límites de la evidencia

La salida del harness fue: `Operations=104; successful observed capacity=139.5;
max latency ms=333.8; failed requests=24`. Las 24 operaciones contabilizadas
como fallidas corresponden, según las aserciones aprobadas del escenario, a
condiciones de idempotencia esperadas; no equivalen a 24 fallos de prueba.
La cifra de 139,5 suma capacidad comunicada por respuestas exitosas de PutItem,
Query y dos GetItem, sin separar lectura de escritura ni tabla de índice.

El contador no incluye las operaciones secuenciales de limpieza ni permite
conocer reintentos internos del SDK, throttling, capacidad consumida por
condiciones fallidas o almacenamiento. Tampoco registra todas las latencias.
Las comprobaciones independientes previas y posteriores consumieron 1 unidad
de escritura y 1 unidad de lectura consistente respectivamente; no están
incluidas en la cifra del harness. No es posible calcular el costo total de la
ejecución ni desglosar WRU/RRU con esta evidencia.

F4A.1 estimó 121 WRU, 1 RRU eventual y 44.157 bytes para **una partida con 100
eventos**. Esta ejecución usa varias partidas con un evento cada una, duplicados,
actualizaciones y limpieza. Las cifras no son directamente comparables y la
telemetría actual no permite validar la estimación F4A.1.

## Pendiente y recomendación

**NO-GO para cerrar F4B.4**: completar instrumentación de WRU y RRU por tabla e
índice, operaciones de limpieza, reintentos, throttling y almacenamiento; medir
una fixture comparable con F4A.1 en una ejecución sintética autorizada. Verificar
también los casos solicitados de agregación histórica y segmentación por campeón,
rol y cola, que este escenario no comprueba de forma independiente. El objetivo
de $5/mes no es una garantía de gasto máximo. #114 sigue bloqueando datos Riot
reales, ingesta, backfill y API pública.
