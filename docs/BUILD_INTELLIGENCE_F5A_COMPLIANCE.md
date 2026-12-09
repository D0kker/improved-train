# Build Intelligence — revisión de cumplimiento y activación F5B

Revisión de fuentes oficiales: 2026-12-09. **NO-GO para ingesta Riot real**.
Esta matriz contrasta el producto y el código actual con las fuentes públicas;
no acredita el registro, auditoría, tipo de clave ni autorización de Riot.
El PO presentará la solicitud. Las flags de persistencia real, backfill y API
histórica pública permanecen apagadas.

Fuentes: [políticas generales](https://developer.riotgames.com/policies/general),
[League of Legends](https://developer.riotgames.com/docs/lol),
[Portal y claves](https://developer.riotgames.com/docs/portal),
[términos de API](https://developer.riotgames.com/terms) y
[catálogo oficial de colas](https://static.developer.riotgames.com/docs/lol/queues.json).
Riot puede cambiar estas reglas; volver a comprobarlas antes de la activación.

## Matriz de cumplimiento

| Tema | Requisito comprobado | Estado del producto y cuestión abierta |
| --- | --- | --- |
| Registro y auditoría | Todo producto debe registrarse; las funciones nuevas deben auditarse mediante el Portal. [General](https://developer.riotgames.com/policies/general#product-registration), [League](https://developer.riotgames.com/docs/lol#registration) | No hay evidencia en el repositorio del registro o aprobación de Build Intelligence. El PO debe presentar el alcance completo, incluido procesamiento de diez personas y timeline, y conservar la respuesta. |
| Tipo de clave | Desarrollo: prototipo privado y caducidad de 24 h; personal: titular o comunidad privada pequeña, sin beta pública; producción: producto abierto a jugadores. [Portal](https://developer.riotgames.com/docs/portal#api-keys) | El piloto solo podría ser privado con una clave personal registrada y adecuada al uso aprobado, o con la clave que Riot indique. No se presume que una clave Development permita operación continua. Apertura pública exige clave Production. |
| Partidas finalizadas y diez participantes | Match-V5 es un servicio soportado; Riot prohíbe información de sesión que otorgue ventaja y análisis de jugadores deliberadamente ocultos. [League](https://developer.riotgames.com/docs/lol#game-integrity) | F5A captura una partida completa de diez participantes aunque la origine uno. Las fuentes no conceden aprobación específica para almacenarlos a todos. Pedir confirmación explícita. El piloto propuesto solo admite partidas finalizadas de colas públicas Summoner's Rift 5v5. |
| Colas personalizadas y modos | El historial de partidas custom no puede mostrarse públicamente sin opt-in específico; de otro modo solo al propio jugador mediante RSO. [League](https://developer.riotgames.com/docs/lol#game-policy) | Se añadió una guarda: solo `CLASSIC`, `MATCHED_GAME`, mapa 11 y colas 400/420/430/440/480/490. Colas 0/custom, ARAM y desconocidas quedan fuera de la captura Build Intelligence. Revisar vigencia de IDs antes del piloto. |
| Identidad y privacidad | Riot recomienda PUUID frente a summoner name y prohíbe identificar/analizar jugadores ocultos. La API puede comunicar solicitudes de borrado por identificadores a través de Riot Channels. [League](https://developer.riotgames.com/docs/lol#summoner-names-to-riot-ids), [Términos](https://developer.riotgames.com/terms) | PUUID se guarda como identidad estable, nombre/tag como atributos mutables; no hay desanonimización deliberada. La API existente **sí devuelve PUUID en rutas/respuestas de jugadores**; antes de publicación, minimizar esa exposición. Falta un procedimiento comprobado de borrado por identificador. |
| Retención de detalle y timeline | Las cuatro fuentes no fijan un plazo universal para estos campos; al terminar la licencia se debe cesar el uso y borrar la información de juego. [Términos](https://developer.riotgames.com/terms) | 30 días es **propuesta**, no permiso. TTL lógico existe, pero su borrado físico es eventual; falta decidir el plazo con Riot/PO y el borrado verificable, incluido GSI y copias. |
| Relaciones | Se prohíbe desanonimizar y usar datos para acosar o contactar usuarios. [General](https://developer.riotgames.com/policies/general#game-integrity), [Términos](https://developer.riotgames.com/terms) | Compañeros/adversarios se derivan de Team ID; rival de línea solo cuando es inequívoco. No afirmar dúos verificados. Preguntar si se pueden conservar y mostrar relaciones históricas identificables de terceros. |
| Estadísticas por campeón/parche/rol/matchup | Riot muestra agregados de jugadores como caso de uso candidato; las decisiones no deben quedar dictadas y no se permite ventaja injusta. [League](https://developer.riotgames.com/docs/lol#game-policy) | El motor actual agrega por parche, campeón, rol y cola. **Matchup por campeón rival aún no está implementado como dimensión consultable**; someter su presentación y umbrales a Riot antes de publicarla. No mostrar tasas de Arena/Augments. |
| Builds históricas | Riot admite herramientas de entrenamiento e información histórica, sujetas a evaluación del caso concreto. [League](https://developer.riotgames.com/docs/lol#game-policy) | API Build Intelligence apagada. Pedir confirmación para publicar inventario, runas, hechizos y orden de compra individuales o agregados; no presentar una build como decisión obligatoria. |
| Publicidad | Monetización requiere producto registrado con estado `Approved` o `Acknowledged`, nivel gratuito y anuncios fuera de propiedades de Riot. Los términos permiten publicidad si se cumplen sus restantes condiciones. [General](https://developer.riotgames.com/policies/general#monetization), [Términos](https://developer.riotgames.com/terms) | No activar anuncios para Build Intelligence antes de verificar estado y ubicación. Informar el modelo publicitario en la solicitud. |
| Atribución | Debe mostrarse el boilerplate legal oficial en un lugar visible. [General](https://developer.riotgames.com/policies/general#core-policies) | No se encontró el texto oficial en `apps/web` durante esta revisión. Debe incluirse y verificarse antes de cualquier piloto con interfaz para jugadores; no se modifica Echo UI en F5B. No confundir registro con endorsement. |
| Partidas activas | Se prohíben ventaja injusta, información de sesión no disponible y análisis de jugadores deliberadamente ocultos. [League](https://developer.riotgames.com/docs/lol#game-integrity) | Build Intelligence solo usa Match-V5 al finalizar la partida. Sin overlay, live client, scouting, recomendaciones en partida ni API pública habilitada. Mantener la separación técnica y de producto. |
| Cuotas y secreto | Respetar `Retry-After` en 429, límites por aplicación/método/servicio y proteger la clave con HTTPS y secreto de servidor. [Portal](https://developer.riotgames.com/docs/portal#rate-limiting), [General](https://developer.riotgames.com/policies/general#developer-safety) | El cliente implementa rate limiter, backoff y concurrencia 3 por proceso. Para el piloto, una sola instancia; con varias, los límites locales no agregan el consumo global. Los [términos de 2013](https://developer.riotgames.com/terms) y el Portal difieren en la cifra histórica de Development; obedecer límites efectivos y headers vigentes, no asumir la cuota más alta. |

**Ambigüedades que requieren respuesta de Riot:** captura y retención de los diez
PUUID/timeline por consulta de uno; relaciones identificables; plazo y modalidad
de eliminación; publicación de builds por individuo y agregados por matchup;
umbral de muestra y forma de presentación. El permiso técnico de un endpoint no
resuelve estas preguntas. La [solicitud preparada](BUILD_INTELLIGENCE_RIOT_APPLICATION.md)
las formula sin afirmar aprobación.

## Latencia y lectura de snapshots

La prueba F5A con Riot simulado midió **14.358,1 ms** para la primera consulta.
La fase incluyó 111 `PutItem` exitosos, 3 `Query`, 121 WRU de tabla, 20 WRU de
GSI y 6,5 RRU de tabla. Cada `PutItem` tardó 79,6 ms en promedio; el harness
impuso 125 ms entre escrituras. Ciento diez intervalos equivalen a 13,75 s, de
modo que el pacing domina la latencia observada. Los 3 `Query` promediaron
206,8 ms. Estas medidas se superponen parcialmente: no permiten atribuir con
precisión cuántos milisegundos fueron serialización, normalización, red o
persistencia. El mock Riot fue local y no representa latencia Riot real.

La tabla y el GSI Development tienen topes configurados de 10 WRU/s y 20 RRU/s
cada uno. Los 121 WRU de tabla por partida imponen una cota teórica aproximada
de 12,1 s a ese máximo sostenido; acelerar las escrituras sin reconsiderar
capacidad puede producir throttling. No se propone cambiar throughput en F5B.
`RecentAsync` y `AnalyzeAsync` esperan `CaptureBuildsAsync` antes de devolver la
respuesta; una primera consulta puede añadir esos ~14 s, y varios matches
nuevos se capturan secuencialmente. El timeout de la petición es 180 s.

Diez consultas repetidas tardaron 1.619,7 ms; la fase instrumentada consumió
65,5 RRU en 21 `Query`. Cada llamada lee el snapshot completo y vuelve a
consultar el estado META; el harness añadió una lectura de verificación al
final de las diez llamadas. Por eso **65,5 RRU incluye esa verificación** y es
una base conservadora para proyectar diez consultas de usuario. La captura
evita nuevas descargas de detalle/timeline Riot y escrituras. Pasar el estado
de completitud del snapshot ya leído a `CaptureBuildsAsync` eliminaría la
consulta META redundante; una lectura ligera o caché por Match ID podría
reducir más RRU, conservando validez por TTL y recuperación de parciales.
No se hace esa refactorización aquí.

El `AnalysisJobBackgroundService` existente atiende el flujo antiguo de
`MatchIngestionService`; sus endpoints están retirados y su contrato no incluye
captura F5A. Reutilizarlo directamente no desacopla de forma segura esta
persistencia. Un trabajo F5A en segundo plano necesitaría cola acotada,
confirmación durable, límite diario, reintentos idempotentes y estado visible;
no hay infraestructura nueva autorizada. Para el piloto se debe aceptar la
latencia de captura síncrona o implementar y probar ese trabajo acotado en el
backend existente antes de activarlo. Ninguna de estas opciones está activada.

## Piloto controlado: procedimiento preparado, sin ejecución

**Entrada obligatoria:** (1) producto y función registrados con tipo de clave
correcto para acceso privado, respuesta de Riot sobre las ambigüedades y
revisión PO; (2) plazo de retención y procedimiento de borrado/terminación
aprobados; (3) attribution oficial visible y guardas técnicas siguientes
probadas con fixtures; (4) PO
aprueba explícitamente el inicio, alcance, presupuesto y custodia del secreto.

1. Operar una sola instancia privada, sin exposición pública, con clave Riot
   como secreto de runtime solo del backend y credenciales AWS temporales
   DataTester supervisadas. No usar la clave Development como sustituto de una
   clave apropiada ni reactivar F4C. Registrar el estado y vencimiento de ambas
   sesiones sin registrar sus valores. El lanzador DataTester de F5A oculta la
   clave Riot y fija `DynamoDb:Enabled=false`: **no sirve para activar el
   piloto**; preparar una variante privada, sin caché SSO compartida ni
   secretos en disco/logs, y probar su apagado antes de usar datos reales.
   Iniciar con consultas `RecentAsync` de
   una sola partida por petición; no usar `AnalyzeAsync` para descubrir
   historiales de los diez jugadores durante la primera ventana. Configurar
   `RIOT_REQUEST_CONCURRENCY=1`, `Riot__ShortWindowRequests=1`,
   `Riot__ShortWindowSeconds=1`, `Riot__LongWindowRequests=50` y
   `Riot__LongWindowSeconds=120`, o límites menores si los headers/clave los
   exigen. Respetar siempre `Retry-After` y detenerse ante 429 sostenidos.
2. Configurar **30 días de retención solo si Riot/PO lo aceptan**. Excluir
   custom/colas no autorizadas, partidas activas y registros sin diez PUUID
   válidos. Sin backfill. Mantener `BuildIntelligence:Api:Enabled=false`.
3. Antes de poner `BuildIntelligence:DynamoDb:Enabled=true`, implementar un
   contador durable y atómico de **máximo 100 Match ID nuevos por día UTC**,
   compartido entre peticiones y reinicios, con rechazo fail-closed cuando se
   alcance el cupo. Hoy **no existe**: la deduplicación por Match ID no limita
   el número diario. Probar concurrencia y reinicio con mocks.
4. Implementar un índice/ledger o mecanismo equivalente para localizar todos
   los Match ID que contienen un PUUID, y una operación de borrado/ocultación
   verificable de sus filas, timeline y derivados. Los PK actuales empiezan por
   Match ID y el GSI es por dimensión de build; no permiten enumerar por PUUID
   sin escanear toda la tabla. Definir cómo recibir y atender solicitudes de
   Riot Channels y del interesado, y cómo evitar reingesta tras borrado.
5. Añadir telemetría de F5A: partidas nuevas/completas/parciales, eventos,
   `PutItem`/`Query`, WRU/RRU, latencia p50/p95, retries/429, fallos y consumo
   diario. El `Observer` del repositorio existe, pero no está conectado a
   métricas operativas F5A en el runtime. Alertar por uso anómalo y revisar
   facturación diaria. La meta USD 5/mes es objetivo, no límite de gasto.
6. Verificar todo con fixtures y mocks; después efectuar una ventana privada
   pequeña bajo autorización PO. Medir las primeras partidas reales frente a
   la proyección y detener si hay 429 sostenidos, errores parciales, acceso no
   autorizado, desviación de coste o problemas de privacidad. Reanudar los
   parciales por los estados independientes de detalle/timeline; no repetir
   innecesariamente detalle completo.
7. Interruptor de apagado actual: devolver
   `BuildIntelligence:DynamoDb:Enabled=false` y reiniciar la instancia. Esto
   corta captura y lectura DynamoDB; no es una flag dinámica. Dejar
   `BuildIntelligence:Api:Enabled=false`, backfill deshabilitado y revisar la
   cola/cupo antes de reactivar.

La propuesta de **100 partidas nuevas/día** no limita por sí sola el número de
llamadas Riot: cada consulta puede listar IDs, pedir detalle y timeline, y
`AnalyzeAsync` consulta historiales de hasta diez participantes. El limitador
actual es local al proceso. El cupo y la observabilidad deben controlar tanto
partidas persistidas como llamadas por endpoint y región.

## Modelo de coste actualizado

Medición AWS F5A para una partida sintética de 10 participantes y 100 eventos:
**141 WRU** (121 tabla + 20 GSI), **6,5 RRU** durante la consulta inicial y
**65,5 RRU** en la fase de diez consultas repetidas más una verificación del
harness. **70.613 bytes** es estimación de
atributos almacenados, incluido GSI. No son máximos por partida real: tamaño
de ítems, número de eventos y reintentos varían.

Con 100 partidas nuevas/día durante 30 días, 30 días de retención estable y
una consulta inicial por partida:

| Concepto | Volumen mensual | Cálculo de referencia USD |
| --- | ---: | ---: |
| Escrituras tabla + GSI | 423.000 WRU | 0,2644 |
| Lecturas iniciales | 19.500 RRU | 0,0024 |
| Almacenamiento estimado al día 30 | 211.839.000 bytes (~0,212 GB) | hasta 0,0530/mes a tarifa marginal; el primer mes crece gradualmente |
| Total orientativo sin consultas repetidas | — | ~0,320 |
| Diez consultas repetidas por partida, si ocurren | 196.500 RRU adicionales | +0,0246; total ~0,344 |

Tarifas de referencia Standard on-demand en us-east-1: USD 0,625/millón WRU,
USD 0,125/millón RRU y USD 0,25/GB-mes de almacenamiento marginal, sin aplicar
franquicias ni descuentos. [Precios actuales de DynamoDB](https://aws.amazon.com/dynamodb/pricing/).
No es cotización ni presupuesto máximo: excluye lecturas/escrituras
condicionales, parciales, reintentos, borrados, TTL retrasado, PITR/copias,
CloudWatch, transferencia, cómputo, impuestos, tráfico previo de la tabla y
variación de eventos. El tope físico de 10 WRU/s afecta viabilidad de picos
aunque el promedio mensual sea bajo. Comparación válida: la referencia F4B.4
usaba 100 eventos y 121 WRU totales; F5A usa 141 (+20) y 70.613 frente a
52.229 bytes estimados (+18.384, ~35,2 %).

**Resultado:** NO-GO para ingesta real hoy. Faltan respuesta/estado de Riot,
selección de clave y retención, control de borrado por identidad, cupo diario
atómico, telemetría F5A, lanzador privado de piloto y autorización final del PO.
La guarda de colas quedó
implementada y probada; no se habilitó captura real.
