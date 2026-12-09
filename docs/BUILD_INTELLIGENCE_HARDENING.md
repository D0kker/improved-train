# F4A.1 — evidencia local y checkpoints

Los 30 archivos iniciales se preservan. HEAD sigue en `6b452208a3aa`;
no se crearon commits ni se modificó Echo UI. Se añaden configuración Development,
estimador de tamaños, prueba TTL y este informe. No se inicia F4B.

## Retención y límites candidatos

`RetentionDays` es nullable y no define retención para datos reales. Development
propone 30 días con persistencia apagada. `expiresAt` es epoch en segundos,
calculado desde `GameEndTimestamp`, para metadata, participantes y eventos.
Repetir el mismo snapshot conserva la expiración, incluso al completar datos.
Cambiar la fecha o la política en snapshots incompletos requiere una migración
controlada: la configuración no debe cambiarse durante una carga.

CloudFormation habilita TTL sobre `expiresAt`. La consulta GSI aplica filtro
de expiración y validación defensiva local, preservando el cursor incluso si una
página queda vacía. Filtrar no reduce RRU. Los registros antiguos sin expiresAt
siguen siendo legibles: antes de cargar datos reales se requiere migración y #114.
No existen agregados materializados. El adaptador DynamoDB desactiva la caché de
agregados para evitar devolver muestras cuyo TTL ya venció. Las fuentes sintéticas
conservan single-flight/caché. Una caché sensible al menor expiresAt es trabajo
posterior; no se cambia el esquema de almacenamiento.

Tabla y GSI tienen parámetros separados, candidatos 10 WRU/s y 20 RRU/s cada
uno. Estos máximos y AWS Budgets no garantizan un límite monetario: almacenamiento,
otros servicios, ventanas de consumo y retrasos de alertas siguen facturándose.
Con 121 WRU/partida, 10 WRU/s limita fuertemente la velocidad de carga y puede
producir throttling; retry sigue limitado a 4 intentos.

## Medición reproducible

`BuildRetentionTests` captura las escrituras reales del repositorio sin AWS:
10 participantes sintéticos, 100 compras, 1 metadata. El estimador suma nombres
UTF-8, valores, overhead de colecciones (3 bytes y 1 por elemento), números
aproximados según dígitos y 100 bytes de almacenamiento por registro/entrada GSI.
No confunde JSON del SDK con bytes DynamoDB. El límite conservador anterior de
350 KiB basado en JSON permanece como validación adicional.

| Medida fixture | Resultado |
|---|---:|
| Registros fuente | 111 |
| Promedio de tamaño lógico | 237,69 bytes |
| Máximo | 570 bytes |
| Timeline total lógico | 20.499 bytes |
| WRU base, redondeo por PutItem a 1 KiB | 111 |
| WRU adicionales GSI ALL | 10 |
| Storage base + GSI + overhead | 44.157 bytes |
| Query eventual de los 10 participantes, antes de filtrar | 1 RRU |

Query redondea el total evaluado por solicitud a bloques de 4 KiB y aplica 0,5
RRU por bloque eventual, mínimo 0,5. Páginas separadas redondean separadamente.
Un Put de actualización paga según el mayor tamaño anterior/nuevo; la proyección
GSI también se actualiza. Repetir un snapshot incompleto puede volver a escribir
todos sus registros. Duplicados completos rechazan la condición: no son gratuitos,
pues las condiciones fallidas consumen lectura. Hits de caché evitan consultas;
para DynamoDB la estimación actual debe usar hit ratio cero.

| Partidas únicas/mes | WRU nuevas | RRU (1 consulta/partida) | GiB añadidos |
|---:|---:|---:|---:|
| 1.000 | 121.000 | 1.000 | 0,0411 |
| 10.000 | 1.210.000 | 10.000 | 0,4113 |
| 100.000 | 12.100.000 | 100.000 | 4,1125 |
| 1.000.000 | 121.000.000 | 1.000.000 | 41,1246 |

Estas mediciones locales de fixture no son consumo AWS ni representan todos los
matches: faltan runas/inventario largo y PUUIDs de longitud real. El borrado TTL
es asíncrono; 30 días no garantiza eliminación física exacta en esa fecha.

Alternativa candidata: diez documentos timeline agrupados por participante con
listas de eventos (~2–3 KiB por documento en esta fixture) podrían bajar de
100 WRU de eventos a ~20–30 WRU y reducir overhead por registro. Ese rango es
orientativo, no una medición implementada. Cada actualización reescribiría el
documento agrupado y exige chunking antes de 400 KiB. No se implementa: requiere
aprobación arquitectónica y benchmark con datos más representativos.

## Estabilidad

El test de GC comprobaba un WeakReference desde la continuación async que podía
seguir conservando temporalmente el resultado. Se ejecuta el análisis sobre una
pila dedicada y se espera su terminación antes del GC, manteniendo vivos servicio
y caché, las tres rondas originales de GC y la aserción de recolección. Pasaron
12 ejecuciones focalizadas y la suite completa. Es una hipótesis respaldada por
el aislamiento del test; no se obtuvo un heap dump que pruebe la raíz del fallo
original ni evidencia de presión externa del host. No se desactiva ninguna prueba.

## Cinco commits propuestos, en orden

1. `feat(build-intel): add Match-V5 build models and normalization`: RiotMatchData,
   RiotApiClient, BuildModels, MatchBuildNormalizer, TimelinePurchaseProcessor.
2. `feat(build-intel): add DynamoDB repository and local persistence`: paquete SDK,
   csproj, IBuildSnapshotRepository, DynamoDbBuildRepository, DynamoDbSizeEstimate,
   pruebas de repositorio/TTL/local, Compose y script. Depende de 1.
3. `feat(build-intel): add historical build statistics`: BuildStatistics y tests
   BuildIntelligenceTests (que también cubren 1/2). Depende de 1/2.
4. `feat(build-intel): add fail-closed historical build API`: contratos, opciones,
   servicio, adaptadores, mapping, Program, appsettings y tests HTTP. Depende de 3.
5. `docs(build-intel): document AWS preparation and cost model`: toda documentación,
   plantilla CFN y ResourceMemoryTests. Depende de 4.

Estado histórico de F4A.1 (antes de la autorización posterior): ningún commit se
ejecutó en aquella fase. Se validó el conjunto acumulado: build Release sin
warnings, 138 unitarias (2 skips), 45 integraciones (2 skips), 1 DynamoDB Local
oficial, TTL focalizada, cfn-lint 1.62.0, Compose y diff-check. La compilación de
cada subconjunto aislado todavía no se ha ejecutado: no se certifican checkpoints
independientes a partir del build acumulado de aquella fase. La autorización y
validación posterior de checkpoints se registra en BUILD_INTELLIGENCE_CHECKPOINT.md.

Referencias oficiales consultadas:

- [Tamaño de atributos y overhead](https://docs.aws.amazon.com/amazondynamodb/latest/developerguide/CapacityUnitCalculations.html)
- [Query y unidades consumidas](https://docs.aws.amazon.com/amazondynamodb/latest/developerguide/Query.Other.html)
- [TTL y exclusión de expirados](https://docs.aws.amazon.com/amazondynamodb/latest/developerguide/ttl-expired-items.html)
- [Máximos on-demand](https://docs.aws.amazon.com/amazondynamodb/latest/developerguide/on-demand-capacity-mode-max-throughput.html)
