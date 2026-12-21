## D-052 — Captura integral global de Match-V5 en F5A

- Fecha: 2026-12-09
- Estado: implementada y validada con fixtures, DynamoDB Local y captura
  sintética en DynamoDB Development mediante DataTester temporal; Riot real,
  backfill y API pública permanecen deshabilitados por #114.
- Decisión: una partida finalizada con diez participantes en dos equipos de
  cinco se deduplica por Match ID global. Se conservan cola/modo/mapa. Se derivan
  compañeros y adversarios desde Team ID; el rival de línea solo se guarda ante
  una posición única. Detalle e historial de objetos tienen completitud
  independiente; los eventos se ordenan por timestamp y orden de origen, sin
  fabricar datos ausentes. La captura Build Intelligence admite únicamente
  partidas finalizadas `CLASSIC`/`MATCHED_GAME` en mapa 11 y colas públicas
  400/420/430/440/480/490; custom y modos no revisados quedan fuera.
- Razón: una consulta de cualquiera de los participantes debe producir una
  observación para cada jugador sin duplicar la partida ni volver a descargar
  detalles completos.
- Consecuencias: `pk` queda `MATCH#{matchId}` y la región es atributo. El orden
  estable forma parte de la clave timeline. La lectura de snapshots completos
  cuesta más RRU que consultar solo el GSI; las estimaciones locales están en
  `docs/BUILD_INTELLIGENCE_DYNAMODB.md` y no sustituyen una medición AWS. La
  restricción de colas reduce el alcance del piloto y requiere revisar el
  catálogo oficial si Riot cambia IDs; no acredita aprobación de Riot.

## D-050 — PKI local Docker y acceso IAM F4C acotado

- Fecha: 2026-12-09
- Estado: aprobada por el PO; implementación lista, despliegues pendientes.
- Decisión: usar IAM Roles Anywhere con una CA Development autogestionada en OpenSSL dentro de Docker. La clave CA cifrada queda bajo custodia del propietario en `/data/pki/improved-train-dev/`; CA RSA-4096 1825 días, certificado cliente RSA-3072 90 días y renovación recomendada 30 días antes del vencimiento. Sesiones AWS duran 900 segundos. Provisioner y rol CFN usan permisos y recursos nombrados; el trust y Profile runtime quedan apagados al inicio y al cierre de pruebas.
- Razón: mantener costo incremental AWS de autenticación en USD 0, evitar credenciales permanentes y limitar la superficie de custodia, conservando los harnesses de identidad y DataTester existentes.
- Consecuencias: el contenedor reduce superficie, pero no es frontera contra root/administradores Docker. IAM no restringe el documento trust en `CreateRole` ni enlaza `ImportCrl` a Trust Anchor; revisar propiedades del Change Set y tags/CRL. No se crea CA ni se despliega plantilla hasta ejecutar las intervenciones administrativas y ceremoniales del handoff. Ingesta real continúa bloqueada por #114.

# Decisiones del proyecto

Vigente para el runtime del checkout: **D-042 — stateless, sin base de datos ni jobs**. Las decisiones anteriores se conservan como historia; no deben interpretarse como requisitos de persistencia actuales. Los servicios activos siguen en T03 hasta un despliegue autorizado por separado.

## D-048 — Modelo DynamoDB de builds históricas preparado, no conectado

- Fecha: 2026-12-08
- Estado: implementada en worktree aislado; pendiente de aprobación #114 y de
  cuenta, región y costos antes de cualquier aprovisionamiento.
- Decisión: usar una tabla DynamoDB `PAY_PER_REQUEST` por entorno, cifrada, con
  PK/SK para partida, participante y timeline, y un GSI por
  `patch+championId+role+queueId`. Los registros llevan `build-v1`, conservan
  `gameVersion` exacta y normalizan el parche a `major.minor`. Las escrituras
  usan `attribute_not_exists(pk)` y la persistencia está desactivada por defecto.
- Razón: preparar consultas históricas eficientes sin `Scan`, mezclar parches
  silenciosamente ni reemplazar PostgreSQL/stateless antes de resolver
  cumplimiento, retención, IAM y costo.
- Consecuencias: CloudFormation es solo revisión; PITR queda parametrizado y no
  hay credenciales/ARNs. El repositorio se registra solo cuando la feature flag
  está habilitada, apagada por defecto; sin ella no hay llamadas DynamoDB ni
  captura de Build Intelligence. Datos ausentes permanecen ausentes/NULL.

## D-049 — Persistencia local idempotente y estadísticas internas sin API

- Fecha: 2026-12-08
- Estado: implementada en la fase 2, pendiente de revisión del PO.
- Decisión: aislar el SDK mediante `IDynamoDbStore`, usar escrituras
  condicionales que permiten reemplazar solo registros incompletos, reintentar
  throttling/errores 5xx con backoff y jitter, devolver fallos parciales sin
  PUUIDs y paginar el GSI mediante cursor opaco. El motor estadístico opera solo
  sobre observaciones sintéticas y exige dimensiones exactas de parche, campeón,
  rol y cola.
- Razón: probar concurrencia, recuperación y agregación sin endpoint Riot, AWS
  ni dependencia de un servicio externo; mantener la persistencia apagada por
  defecto y evitar mezclar parches.
- Consecuencias: el test usa un emulador determinista compatible con las
  operaciones low-level ejercitadas, no certifica DynamoDB Local administrado.
  La consistencia eventual del GSI, particiones calientes y costo por retry
  quedan documentados para la conexión AWS posterior.

## D-001 — Foundation documental antes del código

- Fecha: 2026-08-29
- Estado: cumplida
- Decisión: preservar la especificación original y crear primero la documentación, configuración de agente, memoria y roadmap; el código de Sprint 1 será una entrega posterior.
- Razón: el documento exige no construir todo de una vez y el repositorio inicial no contenía estructura, toolchains ni decisiones implementadas que pudieran verificarse.
- Consecuencias: la foundation quedó preservada antes del código; Sprint 1 convirtió después el repositorio en una aplicación ejecutable.

## D-002 — Identidad, secreto y fuente de verdad

- Fecha: 2026-08-29
- Estado: aceptada por especificación
- Decisión: usar PUUID como identidad interna, mantener la Riot API key solo en API/worker y usar PostgreSQL como fuente de verdad con deduplicación por Riot match ID.
- Razón: los Riot IDs pueden cambiar, la key no debe llegar al navegador y reutilizar partidas reduce coste y consumo de la API.
- Consecuencias: los contratos, entidades, índices, logs y tests deberán preservar estos límites desde Sprint 1.

## D-003 — Continuidad versionada para Codex

- Fecha: 2026-08-29
- Estado: aceptada
- Decisión: usar `AGENTS.md` como instrucciones persistentes, `docs/PROJECT_CONTEXT.md` como contexto vivo, este archivo como registro de decisiones, `.codex/config.toml` para habilitar memoria y `.agents/skills/lol-network-analyzer` como skill de alcance repositorio.
- Razón: replica el resultado útil del patrón de Vigilant con las rutas actuales de Codex y sin copiar memoria global, credenciales o datos específicos de otro proyecto.
- Consecuencias: cada cambio relevante debe mantener estos documentos alineados con la evidencia real del repositorio.

## D-004 — Red deshabilitada por defecto para el agente

- Fecha: 2026-08-29
- Estado: aceptada
- Decisión: mantener `sandbox_workspace_write.network_access = false` en la configuración versionada.
- Razón: instalaciones, llamadas externas y cambios remotos deben ser visibles y autorizados de forma proporcional; la aplicación tampoco debe hacer llamadas accidentales a Riot durante pruebas.
- Consecuencias: restaurar dependencias o consultar servicios desde shell puede requerir aprobación explícita del entorno.

## D-005 — Adoptar .NET 10 LTS y Node 24

- Fecha: 2026-08-30
- Estado: aceptada
- Decisión: implementar API/worker con .NET 10 y frontend con Node 24/Next.js 16, en lugar del .NET 9 provisional de la especificación.
- Razón: evita iniciar el proyecto sobre una versión STS próxima al fin de soporte y usa el baseline vigente del frontend.
- Consecuencias: SDK, paquetes, CI e imágenes fijan esas familias; un cambio mayor exige validación completa.

## D-006 — Ingesta API acotada antes de jobs persistentes

- Fecha: 2026-08-30
- Estado: aceptada para Sprint 2
- Decisión: sincronizar como máximo 20 partidas por petición en Sprint 2; jobs durables, progreso, exclusión concurrente y refresh se implementan en Sprint 6.
- Razón: demuestra reutilización, deduplicación y persistencia sin introducir prematuramente una cola.
- Consecuencias: la ruta síncrona no es el diseño final para historiales grandes.

## D-007 — Superficie privada por 38080

- Fecha: 2026-08-30
- Estado: aceptada
- Decisión: publicar únicamente Next.js por `38080`; API, worker, PostgreSQL y Redis quedan internos. PostgreSQL 18 monta el volumen en `/var/lib/postgresql`.
- Razón: reduce superficie expuesta y conserva la disposición versionada del clúster PostgreSQL 18+.
- Consecuencias: una exposición pública requiere HTTPS y el endurecimiento de Sprint 7.

## D-008 — Flujo PO/Codex en GitHub Project

- Fecha: 2026-08-30
- Estado: aceptada por el PO
- Decisión: usar `Por hacer`, `Listo para Codex`, `En curso`, `Bloqueado` y `Completado`; crear/refinar/priorizar/mover historias no requiere confirmación adicional. Codex puede delegar y siempre revisa la integración.
- Razón: el PO selecciona trabajo moviéndolo a `Listo para Codex` sin fricción administrativa.
- Consecuencias: completar exige evidencia; la autorización no cubre borrado de datos, publicación de V1 o migración de arquitectura no aprobada.

## D-009 — Score de relación heurístico y explicable

- Fecha: 2026-08-30
- Estado: aceptada para Sprint 4
- Decisión: calcular un score determinista acotado a 0–100 con pesos, ventanas y umbrales configurables; persistir además una etiqueta `LOW`, `MEDIUM`, `HIGH` o `VERY_HIGH`.
- Razón: combinar cantidad, recencia, consecutividad y mismo equipo permite ordenar evidencia sin fingir precisión estadística.
- Consecuencias: el score y confidence nunca se describen como probabilidad ni verifican un duo; API/UI deberán exponer los factores observables y las pruebas fijarán los límites inclusivos 25, 50 y 75.

## D-010 — Snapshot global y simétrico de relaciones

- Fecha: 2026-08-30
- Estado: aceptada para Sprint 4
- Decisión: reconstruir todas las parejas canónicas desde PostgreSQL y reemplazar el snapshot completo en una transacción. Para cada pareja, recencia y consecutividad se calculan sobre la unión cronológica de los historiales de ambos jugadores; la evaluación usa la fecha de la partida persistida más reciente.
- Razón: la unión evita depender de cuál UUID quedó como `player_a`, y una fecha derivada de los datos hace que reprocesar el mismo conjunto produzca exactamente el mismo resultado.
- Consecuencias: las consultas se proyectan en lotes configurables y no llaman a Riot; exclusión concurrente y ejecución durable siguen reservadas para Sprint 6.

## D-011 — Clasificación prudente de posibles premades

- Fecha: 2026-08-30
- Estado: aceptada para Sprint 4
- Decisión: clasificar una relación únicamente cuando supera simultáneamente mínimos configurables de partidas juntas, proporción de mismo equipo y confidence; distinguir `possible premade` de `likely premade` y omitir la etiqueta cuando la evidencia es insuficiente.
- Razón: la coincidencia histórica no demuestra intención, amistad ni identidad oculta; umbrales explícitos permiten auditar el resultado y ajustar el MVP sin fingir probabilidad.
- Consecuencias: la etiqueta se deriva al consultar la relación y no se persiste como hecho; contratos y UI deben explicar factores y mantener lenguaje de inferencia.

## D-012 — Alcance de Sprint 8: insights históricos seguros

- Fecha: 2026-08-30
- Estado: planificado
- Decisión: reservar Sprint 8 para historial A–B, evolución temporal, rankings de `most seen`/`best teammate`/`nemesis`, contratos de insights y tarjetas descargables bajo demanda.
- Razón: son extensiones derivadas de datos ya persistidos y no deben desplazar jobs, rate limiting, privacidad ni readiness V1 de Sprints 6–7.
- Consecuencias: toda comparación usa partidas terminadas y orden estable; compartir queda condicionado a decisiones de privacidad y nunca publica automáticamente.

## D-013 — Trayectoria personal a servicio público sostenible

- Fecha: 2026-08-30
- Estado: aceptada como objetivo de producto
- Decisión: desarrollar primero una herramienta privada útil para el propietario y evolucionarla gradualmente hacia un sitio público para muchas personas; evaluar publicidad u otra monetización únicamente después de validar cumplimiento Riot, privacidad, seguridad, capacidad operativa y valor transformativo.
- Razón: permite aprender con un caso real sin prometer publicación, ingresos ni escala antes de tener evidencia y aprobaciones necesarias.
- Consecuencias: Sprints 1–5 priorizan utilidad y exactitud; Sprints 6–7 preparan operación y readiness; cualquier monetización pública requiere una decisión posterior y mantiene un acceso gratuito no invasivo.

## D-014 — Familiaridad histórica sin información futura

- Fecha: 2026-08-30
- Estado: aceptada para Sprint 5
- Decisión: para una partida objetivo, considerar anterior únicamente una partida del owner cuya clave `(occurred_at, riot_match_id)` sea lexicográficamente menor; el denominador contiene jugadores identificables distintos del owner y sin duplicados.
- Razón: el timestamp puede empatar y un orden total estable evita resultados no deterministas o evidencia futura. Los conteos hacen auditable el porcentaje.
- Consecuencias: la familiaridad devuelve conocidos, desconocidos, total evaluable, porcentaje y razón de insuficiencia; no añade win-rate ni un score alternativo y se calcula sin llamadas a Riot.

## D-015 — Grupos como cliques máximos y acotados

- Fecha: 2026-08-30
- Estado: aceptada para Sprint 5
- Decisión: un posible grupo recurrente de 3–5 jugadores exige que todas sus parejas tengan al menos clasificación `possible premade`; solo se emiten cliques máximos canónicos y se permiten cliques máximos solapados.
- Razón: una cadena de relaciones no prueba cohesión del grupo y emitir todos los subgrupos produciría resultados redundantes y trabajo combinatorio innecesario.
- Consecuencias: IDs ordenados, etiqueta no concluyente, clasificación determinada por la pareja más débil y límites configurables de candidatos y combinaciones con fallo explícito al excederlos.

## D-016 — Red ego de profundidad uno y límites aplicados

- Fecha: 2026-08-30
- Estado: aceptada para Sprint 5
- Decisión: el primer contrato de red devuelve únicamente el owner y sus relaciones directas, reutiliza el orden estable de relaciones y aplica máximos configurables de nodos y aristas; la respuesta informa totales disponibles, límites y truncamiento.
- Razón: una red acotada es explicable, permite una tabla equivalente y evita consultas o renderizados sin límite durante el MVP.
- Consecuencias: `minimumConfidence` y `minimumScore` filtran antes de calcular totales; PUUID sigue siendo la identidad pública técnica disponible en este contrato, sin exponer IDs de base ni `raw_data`; ampliar profundidad requiere una historia explícita.

## D-017 — Adopción selectiva de GM-02 y GM-03

- Fecha: 2026-08-30
- Estado: aceptada para planificación
- Decisión: incorporar medición de consultas, caché y resiliencia en Sprint 6; concentrar cumplimiento, privacidad, seguridad, HTTPS, backups e incident response en Sprint 7; evaluar monetización solo después del go/no-go público.
- Razón: las investigaciones contienen recomendaciones útiles junto con cifras y afirmaciones no respaldadas o incompatibles con el orden del producto.
- Consecuencias: no se adopta un SLA de eliminación de 24 horas, remapeo de PUUID por cambio de key, metas arbitrarias de latencia/cobertura ni autenticación por defecto; cualquier decisión temporal sobre Riot se verifica otra vez en fuentes oficiales al implementarse.

## D-018 — Premades visibles como grupos máximos y códigos accesibles

- Fecha: 2026-08-30
- Estado: aceptada para Sprint 5
- Decisión: en el detalle de partida, evaluar relaciones únicamente entre participantes visibles del mismo equipo; mostrar cliques máximos de 3–5 y parejas detectadas solo cuando no estén contenidas en un grupo mayor. Etiquetar siempre como `Posible premade`, añadiendo `evidencia alta` cuando todas las parejas superen el umbral fuerte.
- Razón: los dúos también son útiles, pero repetir cada pareja de un grupo produciría ruido. El historial no demuestra que los jugadores hayan entrado juntos en esa partida.
- Consecuencias: cada grupo recibe un código determinista `P1`, `P2`, etc. y un tono visual; código, etiqueta y lista de integrantes garantizan que el color no sea el único identificador. Los solapamientos legítimos muestran varias insignias en el jugador.

## D-019 — Grafo SVG progresivo sin dependencia de producción

- Fecha: 2026-08-31
- Estado: aceptada para Sprint 5
- Decisión: representar la red ego acotada con SVG nativo, controles HTML y una tabla semántica equivalente en vez de incorporar Cytoscape/D3 durante el MVP.
- Razón: profundidad uno y máximo 50 nodos no justifican todavía el peso, mantenimiento y superficie de una dependencia; la tabla conserva toda la funcionalidad informativa si falla o no se usa el mapa.
- Consecuencias: zoom, pan, selección, filtros y reset se implementan localmente; posiciones, radios y grosores son deterministas y probados. Reevaluar una librería solo si aumenta la profundidad o complejidad del grafo.

## D-020 — Perfil local-first y sincronización explícita

- Fecha: 2026-08-31
- Estado: aceptada para Sprint 5
- Decisión: resolver primero Riot ID desde PostgreSQL y cargar resumen, relaciones e historial sin sincronizar; ACCOUNT-V1 se usa para IDs ausentes y MATCH-V5 solo tras la acción explícita `Actualizar 20 partidas`.
- Razón: navegar entre perfiles debe ser rápido, reutilizar datos y no consumir cuota externa por efecto lateral.
- Consecuencias: el resumen expone la fecha local de actualización; los datos vacíos se muestran como tales y los Riot IDs siguen siendo atributos mutables sobre PUUID. Refresh durable y programado pertenece a Sprint 6.

## D-021 — PostgreSQL es la fuente durable de jobs

- Fecha: 2026-08-31
- Estado: aceptada para Sprint 6
- Decisión: persistir el estado completo de cada análisis en PostgreSQL y hacer que el worker reclame trabajo desde esa fuente. Redis podrá acelerar señales o coordinación, pero nunca será la única copia del job.
- Razón: un reinicio de API, worker o Redis no debe perder solicitudes ni su progreso; además, el endpoint de estado necesita una lectura durable y auditable.
- Consecuencias: `analysis_jobs` conserva estado, progreso, código de error seguro y timestamps; los índices `(status, created_at)` y `(puuid, created_at)` preparan claim y deduplicación. La siguiente entrega de S6-001 implementará transiciones atómicas y recuperación de jobs interrumpidos.

## D-022 — Exclusión durable por solicitud y por match

- Fecha: 2026-08-31
- Estado: aceptada para Sprint 6
- Decisión: impedir jobs activos equivalentes con un índice único parcial por `(puuid, requested_count)` y serializar la escritura concurrente de un mismo `riot_match_id` mediante un advisory lock transaccional PostgreSQL.
- Razón: una comprobación previa en aplicación no cierra carreras entre procesos; tanto jobs duplicados como descargas simultáneas pueden llegar desde varias instancias.
- Consecuencias: solicitudes `Queued`/`Running` equivalentes devuelven el job existente, mientras estados terminales permiten reintento. Dos análisis pueden compartir matches sin duplicarlos ni convertir una colisión esperable en fallo del job.

## D-023 — Carril de investigación Para Gemini

- Fecha: 2026-08-31
- Estado: aceptada por el PO
- Decisión: añadir el estado `Para Gemini` al tablero. Codex deja allí únicamente historias de investigación con prompt y entregable; el PO las envía a Gemini y mueve la tarjeta a `Listo para Codex` al adjuntar la investigación.
- Razón: separa investigación externa de trabajo de implementación y mantiene al PO como quien decide qué resultados entran al carril de Codex.
- Consecuencias: `Para Gemini` no autoriza cambios de código ni cierra historias. Codex revisa fuentes, alcance y compatibilidad antes de incorporar cualquier recomendación.

## D-024 — Rate limiting Riot coordinado por proceso y routing

- Fecha: 2026-08-31
- Estado: aceptada para Sprint 6
- Decisión: todas las llamadas Riot de un proceso pasan por un singleton `IRiotRateLimiter` con concurrencia configurable y cooldown compartido para el routing regional configurado. Un 429 registra `Retry-After`; si falta, el cliente usa backoff exponencial acotado y un número finito de reintentos.
- Razón: Riot exige detener llamadas durante `Retry-After`, mientras un retry HTTP genérico no coordina llamadas concurrentes y puede multiplicar solicitudes. El worker concentra la ingesta masiva y el API limita el lookup puntual.
- Consecuencias: la cancelación interrumpe tanto espera como petición; las pruebas usan HTTP simulado. API y worker aún tienen limitadores separados, por lo que un futuro despliegue con múltiples réplicas deberá introducir coordinación distribuida y revalidar límites oficiales antes de escalar.

## D-025 — Caché derivada con Redis y fallback en memoria

- Fecha: 2026-08-31
- Estado: aceptada para Sprint 6
- Decisión: exponer `ICacheService` con TTL e invalidación por tags; usar Redis como caché compartida y memoria local como fallback. Cachear inicialmente el resumen derivado y representar PUUID en claves/tags mediante SHA-256.
- Razón: Redis reduce lecturas repetidas, pero una dependencia temporal no debe reemplazar PostgreSQL ni hacer que su caída impida consultar datos persistidos. Los tags evitan `SCAN` durante invalidación.
- Consecuencias: completar un job o una sincronización invalida el owner; un miss, payload inválido o fallo Redis vuelve a PostgreSQL. El fallback puede conservar una lectura hasta su TTL si otra instancia pierde Redis simultáneamente, por lo que no se usa para información autoritativa ni permanente.

## D-026 — Refresh programado opt-in mediante jobs durables

- Fecha: 2026-08-31
- Estado: aceptada para Sprint 6
- Decisión: persistir como máximo un schedule por PUUID, desactivado por defecto, con frecuencia de 15 minutos a 7 días y cantidad de 1–200 partidas. El worker reclama una ejecución vencida con `SKIP LOCKED`, avanza `next_run_at` y crea el job mediante la exclusión activa existente.
- Razón: el refresh debe ser explícito, reintentable y seguro ante varios workers; no se permiten timers por usuario en memoria ni solapes que consuman Riot innecesariamente.
- Consecuencias: desactivar no borra historial ni jobs; un schedule no reclama Riot directamente, solo encola un job durable. La frecuencia inicial es fija por schedule y una ampliación a cuotas, ventanas o múltiples regiones requiere una historia posterior.

## D-027 — Observabilidad agregada y segura por proceso

- Fecha: 2026-08-31
- Estado: aceptada para Sprint 6
- Decisión: instrumentar con `System.Diagnostics.Metrics` y un snapshot interno por proceso, usando etiquetas de baja cardinalidad. Los logs HTTP incluyen correlación, método, estado y duración, pero omiten ruta/query e identidades de jugador.
- Razón: las rutas contienen Riot ID o PUUID y no son necesarias para operar el MVP; los instrumentos nativos permiten conectar OpenTelemetry después sin imponer ahora un proveedor o dependencia adicional.
- Consecuencias: API y worker exponen `/metrics` únicamente en su red interna actual. Un despliegue público deberá restringir esa superficie y decidir collector/exporter en S7; nunca se agregan API key, raw payload o identificadores de jugador como labels.

## D-028 — Capturar oportunidades relevantes como backlog trazable

- Fecha: 2026-08-31
- Estado: aceptada por el PO
- Decisión: toda oportunidad material detectada durante código, investigación o revisión se registra como historia futura antes de quedar fuera de la conversación. La historia incluye prioridad, alcance, criterios, dependencias y límites.
- Razón: conservar ideas importantes —como los íconos oficiales— sin colarlas en el sprint activo ni perder su contexto de seguridad, accesibilidad, coste o cumplimiento.
- Consecuencias: la captura no autoriza implementación automática ni reordena el sprint actual; el PO mantiene la prioridad moviendo historias a `Listo para Codex`.

## D-029 — Activos de campeón mediante proxy Data Dragon acotado

- Fecha: 2026-08-31
- Estado: aceptada para S8-007
- Decisión: resolver el ID numérico de campeón contra un catálogo Data Dragon versionado y servir el PNG desde una ruta same-origin del servidor con host fijo, caché, validación de tipo y fallback textual.
- Razón: los nombres no coinciden siempre con el identificador de asset y una llamada directa por fila desde el browser aumenta dependencia, superficie y acoplamiento al CDN.
- Consecuencias: `DATA_DRAGON_VERSION` no es secreto y se actualiza de forma explícita; un fallo externo devuelve 404 y la UI conserva nombre/KDA. El ícono de perfil espera un contrato oficial que aporte ese dato y no añade SUMMONER-V4 silenciosamente.

## D-030 — Beta antes de lanzamiento y monetización

- Fecha: 2026-08-31
- Estado: planificada por solicitud del PO
- Decisión: Sprint 9 validará una beta privada multi-región y Sprint 10 preparará un lanzamiento público sostenible. Ambos dependen del go/no-go de cumplimiento/seguridad; publicidad y premium son experimentos reversibles posteriores, no activaciones ni pagos.
- Razón: el objetivo mundial y económico necesita evidencia de utilidad, capacidad, privacidad y coste antes de ampliar tráfico o monetizar.
- Consecuencias: crear/refinar las historias no autoriza desplegar, activar Azure/anuncios, integrar pagos ni declarar GO. Esas acciones requieren sus criterios y autorización explícita correspondientes.

## D-031 — Congelar inversión en el grafo social actual

- Fecha: 2026-08-31
- Estado: aceptada por el PO
- Decisión: mantener funcionando el grafo de profundidad uno tal como está, pero no invertir más tiempo en ampliarlo durante Sprints 7–8 ni convertirlo en dependencia de nuevas funcionalidades.
- Razón: el PO no encuentra útil o clara la visualización actual; tablas, historial A–B, recurrentes, posibles premades y rankings responden mejor las preguntas prioritarias del producto.
- Consecuencias: no se elimina código, API o datos ahora. `UX-001/#82` lo reevaluará únicamente con feedback o petición posterior, comparando mejorar, simplificar, ocultar o retirar de forma reversible.

## D-032 — PROJECT ECHO prioriza encounters y familiaridad

- Fecha: 2026-09-21
- Estado: aceptada por el PO para ECHO-1
- Decisión: distinguir `known player` con uno o más encuentros de `repeated player` con dos o más; hacer de la familiaridad histórica y sus jugadores conocidos la experiencia principal. Relaciones y posibles premades permanecen como contexto secundario, y el grafo pasa a una sección experimental sin nueva inversión.
- Razón: estas capacidades ya se derivan de partidas persistidas y responden directamente a “¿ya jugué antes con esta persona?” sin competir con productos de estadísticas generales.
- Consecuencias: `/known-players` incluye encuentros únicos, `/encounters` conserva recurrentes, y la UI prioriza matches analizados, conocidos, recurrentes, última partida y familiaridad.

## D-033 — Actualización incremental de relaciones afectadas

- Fecha: 2026-09-21
- Estado: aceptada para ECHO-1
- Decisión: después de ingerir partidas nuevas, recalcular y hacer upsert únicamente de las parejas canónicas afectadas usando las partidas persistidas en PostgreSQL; no borrar ni reconstruir el snapshot global en cada sincronización.
- Razón: el reemplazo global crece con todo el corpus aunque una sincronización agregue pocas partidas.
- Consecuencias: el cálculo mantiene orden determinista, `player_a_id < player_b_id`, idempotencia y exclusión transaccional. Una reconstrucción global queda como operación explícita de reparación, no como ruta ordinaria.

## D-034 — Redis opcional mediante proveedor explícito

- Fecha: 2026-09-21
- Estado: aceptada para ECHO-1
- Decisión: `CACHE_PROVIDER=memory` ejecuta API y worker sin Redis; `CACHE_PROVIDER=redis` conserva caché compartida y fallback local. PostgreSQL permanece como fuente de verdad.
- Razón: Redis no aporta valor imprescindible para validar el MVP en una sola instancia y no debe bloquear readiness.
- Consecuencias: Redis usa un perfil opcional de Compose y solo participa en el health check cuando está seleccionado.

## D-035 — Retención de raw JSON pendiente de decisión

- Fecha: 2026-09-21
- Estado: pendiente del PO
- Decisión: conservar `matches.raw_data` durante ECHO-1 como mecanismo de reprocesamiento, debugging controlado y compatibilidad futura. No fijar todavía una eliminación automática ni un periodo de retención.
- Razón: borrar ahora impediría recalcular campos sin volver a consumir Riot; conservar indefinidamente también requiere una decisión informada de privacidad y coste.
- Consecuencias: S7-002 deberá proponer y obtener aprobación para periodo, alcance de borrado/exportación y procedimiento operativo antes de la beta pública.

## D-036 — Contexto automático y parametrizable para la última partida

- Fecha: 2026-10-17
- Estado: aceptada para la vista de última partida
- Decisión: al cargar el dashboard o el detalle de una partida con owner, la web solicita al backend el historial reciente del owner y de hasta nueve participantes visibles de esa partida. Los conteos por defecto son 5 para el owner y 3 por participante; se centralizan en `latestMatchSyncConfig` y admiten los overrides públicos `NEXT_PUBLIC_ECHO_OWNER_MATCH_COUNT`, `NEXT_PUBLIC_ECHO_OTHER_MATCH_COUNT` y `NEXT_PUBLIC_ECHO_OTHER_PLAYER_COUNT`.
- Razón: la tarjeta de última partida debe calcular familiaridad con evidencia reciente sin que el navegador contacte a Riot ni que los límites queden duplicados en varios componentes.
- Consecuencias: la selección es determinista por orden de equipos/participantes y usa PUUID; las solicitudes pasan por la ruta de sincronización existente, continúan mostrando datos locales si alguna falla y respetan el límite de 20 partidas por llamada. Los overrides se aplican al compilar la web y no contienen secretos. La tarjeta y el detalle muestran, cuando existe evidencia previa, resultados contra el jugador principal (victorias/derrotas).

## D-037 — Evidencia temporal para posibles premades

- Fecha: 2026-10-17
- Estado: aceptada para la familiaridad de la última partida
- Decisión: cuando existe owner, la detección de grupos cruza las relaciones del lobby con hasta `PremadeDetection:RecentOwnerMatchCount` partidas recientes del owner. Una coincidencia como rival dentro de esa ventana descarta la señal de premade para la pareja; coincidencias como aliado en fechas distintas elevan la clasificación prudente, sin convertirla en verificación.
- Razón: repetir equipo en fechas distintas es evidencia más útil que una coincidencia aislada, mientras que alternar entre aliado y rival es compatible con emparejamiento casual.
- Consecuencias: la ventana y el mínimo de fechas distintas son configurables; si no se transporta owner se conserva la detección histórica existente. Los resultados siguen usando `possible premade`/`likely premade` y nunca afirman una relación confirmada.

## D-038 — Estado de partida activa exclusivamente server-side

- Fecha: 2026-10-17
- Estado: aceptada para el dashboard de jugador
- Decisión: consultar desde la API (nunca desde el navegador) el summoner-v4 por PUUID y luego spectator-v5 active-games; devolver solo un resumen mínimo de partida activa: cola, inicio, duración y game ID.
- Razón: Riot expone el estado activo mediante endpoints protegidos y la API key debe permanecer en API/worker. La señal es útil en la pantalla principal, pero no amplía el historial de partidas terminadas.
- Consecuencias: 404 de Riot se representa como `null` y no como error; errores de cuota/autorización se degradan a warning en la UI. El endpoint se vuelve a consultar al buscar/refrescar el dashboard.
## D-039 — Excluir la partida objetivo de la evidencia histórica reciente

- Fecha: 2026-10-18
- Estado: aceptada para la optimización del análisis de partidas
- Decisión: cuando se analiza una partida seleccionada, las ventanas de historial solicitadas para el owner y sus participantes deben devolver hasta `count` partidas adicionales, excluyendo el `riot_match_id` objetivo. La partida objetivo sigue disponible para mostrar sus equipos, pero no cuenta como encuentro histórico previo.
- Razón: incluir la partida seleccionada como evidencia inflaría encuentros aliados/rivales y podría producir una inferencia de premade basada en el mismo evento que se está evaluando.
- Consecuencias: la petición de Match-V5 puede solicitar una partida adicional para compensar la exclusión; la deduplicación y caché se realizan por Match ID, y la familiaridad/premade deben mantener la exclusión incluso si el objetivo ya estaba almacenado localmente.

## D-040 — AnalysisJobs en cola acotada dentro de la API

- Fecha: 2026-10-18
- Estado: aceptada para el runtime InMemory actual
- Decisión: los jobs creados por la API se procesan en el mismo proceso mediante `BackgroundService` y un `Channel<Guid>` acotado. El repositorio InMemory usa mutaciones EF rastreadas y un candado de proceso en vez de operaciones SQL relacionales.
- Razón: el ingestion-worker no está declarado en Compose y usa otro almacén InMemory; no puede compartir los jobs de la API.
- Consecuencias: los jobs y resultados se pierden al reiniciar y la capacidad queda limitada a una instancia. La coordinación compartida queda para una decisión futura de persistencia durable.

## D-041 — Métricas de corpus y cobertura histórica explícita

- Fecha: 2026-10-18
- Estado: aplicada para T03
- Decisión: el resumen describe todas las partidas disponibles del owner en InMemory; cinco es el tamaño inicial de consulta. Únicos se deduplica por PUUID y participaciones por (Match ID, PUUID). Familiaridad y grupos de un lobby usan solo evidencia anterior al objetivo. Las vistas distinguen cobertura parcial, insuficiente y error del cero evaluable.
- Razón: los historiales de participantes se solapan y pueden ampliar el corpus del owner; contar filas, reutilizar agregados globales como evidencia previa o ignorar errores parciales produciría cifras engañosas.
- Consecuencias: se conserva el contrato previo con un contador adicional de participaciones y un estado de roster parcial; el porcentaje definitivo solo se presenta con cobertura evaluable. El GET local no certifica cobertura de Riot. Una ventana aislada por consulta necesitaría un contrato posterior explícito.

## D-042 — Procesamiento stateless por solicitud, sin base de datos

- Fecha: 2026-10-18
- Estado: aceptada para T03.5; desplegada localmente por autorización posterior explícita del PO el 2026-10-18 (Panamá), con evidencia en `docs/PROJECT_CONTEXT.md`
- Decisión: búsqueda y análisis seleccionado obtienen todos sus datos desde Riot o caché opcional y calculan sobre objetos locales. La API no registra EF Core, repositorios, jobs, Channel, BackgroundService ni Redis. Los históricos se limitan a cinco del owner y tres por otro participante, excluyendo el objetivo y partidas posteriores con `endTime` y validación local de fechas.
- Razón: el MVP no necesita conservar historiales ni resultados funcionales entre solicitudes. Un proceso sin datos previos debe poder analizar directamente una partida. La arquitectura anterior exigía sincronización/corpus previo y coordinaba estado que el frontend actual no necesita.
- Consecuencias: reemplaza para el runtime las decisiones previas de persistencia (incluyendo D-021–D-026), D-040 sobre jobs y el corpus global de D-041; conserva sus definiciones estadísticas y degradación de cobertura. EF/Redis/repositorios históricos se compilan exclusivamente en el proyecto Legacy para pruebas y benchmark; el worker queda fuera del runtime/Compose. Los endpoints stateful retirados responden 410 y el frontend usa contratos autocontenidos. No existe progreso persistido ni reanudación de jobs. Caché acotada y single-flight solo optimizan llamadas, nunca constituyen un almacén funcional.
- Límites: presupuesto HTTP configurable (180 s por defecto), proxy Next 210 s y cancelación hasta Riot. Benchmarks simulados no certifican duración bajo cuota real; un presupuesto agotado devuelve 504 y requiere reintento explícito. La cuota agregada entre instancias sigue pendiente de diseño antes de escalar.
- Evidencia y contratos: `docs/T03_5_STATELESS_ARCHITECTURE.md`. No autoriza despliegue, reinicio, cambios de secretos ni merge automático.

## D-043 — Admisión acotada, cuota de conexión y presupuestos locales

- Fecha: 2026-10-18
- Estado: aceptada para T03.6 en rama feature; no desplegada
- Decisión: reutilizar ConcurrencyLimiter en una admisión singleton con FIFO, cola y deadline propios; cuota token-bucket en tabla acotada por IP de conexión; no confiar en XFF del proxy Next sin una frontera que lo sanee. Usar503 para falta de capacidad y429 para cuota, con Retry-After. El presupuesto global comienza antes de cola y queda por debajo del navegador/proxy.
- Razón: controlar memoria y trabajo pendiente ante sobrecarga, evitar particiones de clientes ilimitadas y spoofing de identidad, sin nueva infraestructura ni autenticación.
- Consecuencias: usuarios detrás de Next/NAT comparten cuota hasta diseñar ingress confiable. Se conservan objetos locales y ventanas cinco/tres. El limiter Riot existente conserva un único singleton y añade ventanas preventivas configurables y observación app/método; puede esperar de forma conservadora más de lo mínimo conocido. Las cotas de caché/estructuras no son un techo de RSS. Escalar réplicas requiere resolver cuotas agregadas; no se implementa coordinación distribuida.
- Evidencia y límites: `docs/T03_6_RESOURCE_PROTECTION.md`. Cargas exclusivamente simuladas, aisladas y opt-in; sin despliegue ni reinicio de servicios.

## D-044 — Clasificación secundaria por PUUID con snapshot temporal

- Fecha: 2026-10-29
- Estado: implementada en T04.11, pendiente de revisión y sin despliegue.
- Decisión: consultar League-V4 por PUUID en la plataforma del owner mediante un endpoint aditivo independiente; ambas colas comparten caché acotada con TTL predeterminado 300 s y single-flight. Presupuesto propio de hasta cinco segundos después de admisión global; el frontend cancela a los doce segundos. Se reutilizan límites de T03.6 sin ampliar ventanas históricas ni consultar clasificación de participantes.
- Razón: Account-V1/Match-V5 no proporcionan rango actual. El PO lo solicita como dato secundario que no debe bloquear historial o análisis profundo. Un vacío exitoso y un fallo upstream tienen semánticas distintas.
- Consecuencias: una llamada nominal adicional por miss, con posibles reintentos existentes dentro del presupuesto. Snapshot con fecha, degradación a «Rango no disponible» y reintento manual; ninguna persistencia funcional. API anterior mantiene dashboard nuevo sin rango. Emblemas oficiales del mismo origen, fallback neutral y atribución. No autoriza despliegue.
- Evidencia: `docs/T04_11_DASHBOARD_UX_RANKED.md`; catálogo oficial League-V4 consultado el 2026-10-29.

## D-045 — Inventario de Match-V5 mediante sprites compartidos

- Fecha: 2026-11-30. Estado: implementación en revisión, sin despliegue.
- Decisión: incorporar al historial los siete identificadores opcionales del participante consultado y representar los objetos mediante catálogo Data Dragon localizado y láminas same-origin cacheadas.
- Razón: presentar la evidencia ya disponible sin una consulta Riot nueva ni descargar un recurso externo por cada objeto.
- Consecuencias: campos ausentes o inválidos producen inventario desconocido; un objeto no presente en el catálogo versionado permanece desconocido. No cambia el cálculo histórico ni garantiza cobertura de objetos de versiones distintas.

## ECHO-HOME-FIX — Spectator-V5 con PUUID (2026-12-09)

- Estado: implementada en rama, pendiente de revisión.
- Decisión: consultar Spectator-V5 directamente con encryptedPUUID; solo 404 del endpoint de Spectator representa ausencia. El endpoint local active-game presenta 401/403 upstream como 403 seguro; el resto conserva middleware y límites existentes.
- Razón: el contrato oficial requiere PUUID pese al nombre histórico by-summoner. Un Summoner ID puede producir falsos negativos y el lookup previo agrega otra fuente de ausencia incorrecta.
- Consecuencias: se elimina un lookup del owner; sin caché de estado activo, sin cambios a participantes anónimos ni a otros endpoints. 403 no distingue credencial de restricción. Validación real pendiente por 403 de Account-V1. [Evidencia](releases/ECHO_HOME_FIX.md).

## D-050 — API histórica fail-closed y contrato parametrizado

- Fecha: 2026-12-08
- Estado: implementada localmente, pendiente de revisión del PO y bloqueada por #114
- Decisión: usar una ruta histórica de builds por campeón con una vista
  parametrizada (`summary`, `items`, `runes`, `summoner-spells`,
  `purchase-order`) y una ruta separada para parches. Resolver el parche mediante
  `IBuildPatchVersionProvider`; no detectar ni obtener parches desde Riot en esta
  fase y no mezclar parches silenciosamente.
- Razón: evita duplicar handlers y conserva una segmentación estadística estricta
  por esquema, parche, campeón, rol y cola. El consumidor recibe parche solicitado,
  efectivo, versiones completas, cobertura, calidad y Wilson 95%.
- Consecuencias: la API devuelve 404 `historical_builds_disabled` por defecto,
  no expone PUUIDs ni recomendaciones y solo se habilita en pruebas sintéticas.
  La caché en memoria usa TTL y single-flight; una futura invalidación por parche
  se obtiene por clave, sin introducir Redis. Cualquier fallback entre parches
  requiere decisión posterior y debe ser explícito.

## D-051 — Preparación AWS sin credenciales ni recursos en Fase 4A

- Fecha: 2026-12-08
- Estado: propuesta pendiente de aprobación del PO
- Decisión: preparar `us-east-1`, stack `improved-train-build-intel-dev`, tabla
  `improved-train-builds-dev`, PAY_PER_REQUEST, SSE administrado, PITR apagado en
  dev y alerta candidata de `$5/mes`, sin ejecutar AWS ni crear ChangeSets.
- Razón: confirmar identidad, cuenta, costo, retención de 30 días e IAM mínimo
  antes de cualquier cambio externo. El perfil futuro será
  `improved-train-personal`; no se usará `default` ni una credencial corporativa.
- Consecuencias: la retención sintética requiere que el repositorio escriba
  `expiresAt` antes de activar TTL; `Retain` protege contra borrado accidental,
  pero exige limpieza manual para evitar recursos facturables. Las estimaciones
  de WRU/RRU son de planificación local y deberán validarse con CloudWatch tras
  una aprobación independiente.


## D-052 — Captura de detalle desacoplada con spool local durable

- Fecha: 2026-12-09.
- Estado: aceptada para implementación y pruebas sintéticas; activación real pendiente #114/PO.
- Razón: la persistencia F5A añadía ~14,36 s y se disparaba también en recientes. Se necesita confirmar trabajo antes de responder sin introducir infraestructura AWS.
- Decisión: únicamente el objetivo de detalle/análisis encola una proyección normalizada en volumen privado persistente; un BackgroundService con concurrencia uno, cola acotada, backoff, TTL y recuperación reutiliza normalizador/repositorio F5A. Cuota UTC y supresión se coordinan mediante transacciones en la misma tabla; índice inverso se materializa en particiones de esa tabla, sin GSI nuevo.
- Consecuencias: requiere conservar el volumen y una sola instancia privada. Saturación se observa y una consulta posterior puede reintentar admisión; trabajos confirmados sobreviven al reinicio. Coste por partida aumenta por transacciones e índice de privacidad. Borrado completo de partidas evita referencias cruzadas, pero datos legacy sin índice requieren inventario independiente. No habilita ingesta real, backfill, API histórica ni despliegue.
- Evidencia: [captura automática](BUILD_INTELLIGENCE_AUTO_CAPTURE.md).

## D-053 — PostgreSQL local como proveedor activo de Build Intelligence

- Fecha: 2026-12-10.
- Estado: aprobada por PO para trabajo local y validación exclusiva en 8082; no implica permiso Riot para datos reales.
- Decisión: aplazar DynamoDB activo; usar PostgreSQL 18.7 local con Npgsql, migraciones SQL versionadas, relaciones normalizadas más JSONB evaluado y proveedor seleccionado por configuración. La captura conserva el spool durable ya desplegado y añade un ledger relacional de estado de trabajos. DynamoDB queda como proveedor opcional sin inicializar AWS/STS al elegir PostgreSQL.
- Razón: desarrollar e inspeccionar el producto sin dependencia de autenticación ni conectividad AWS, minimizando infraestructura y preservando opción futura de DynamoDB.
- Consecuencias: volumen de DB y volumen de cola necesitan respaldo coordinado; PG está en red Docker interna sin puerto host. La ingestión real sigue cerrada hasta verificar los requisitos de cumplimiento y autorización Riot. TTL se aplica con expiración por partida y worker local.

## D-054 — Autorización del PO para captura privada en PostgreSQL 8082

- Fecha: 2026-12-10.
- Estado: aceptada por el PO para pruebas privadas de desarrollo; no es una aprobación de Riot.
- Decisión: en el único ambiente privado 8082 se permite la captura automática de partidas finalizadas consultadas usando el alcance que el PO confirma para la clave existente. PostgreSQL local y el spool durable son los únicos destinos activos; se fijan 30 días de retención y 100 Match ID nuevos por día. Backfill, API histórica pública y monetización permanecen apagados.
- Razón: validar persistencia y análisis local de partidas consultadas sin habilitar publicación ni infraestructura AWS.
- Consecuencias: #114 permanece abierta para comprobar el registro/auditoría y requisitos Riot antes de cualquier publicación; el uso real se mantiene restringido al sandbox privado y requiere conservar el secreto en runtime. Esta autorización interna no representa conformidad, licencia ni auditoría Riot.


## D-055 — Tier List observada en PostgreSQL y contexto explícito

- Fecha: 2026-12-10.
- Estado: sustituida por D-056 en sus reglas estadísticas y de agrupación.
- Se conserva PostgreSQL/Npgsql, el contexto explícito por parche/cola/región,
  la visibilidad posterior al cálculo y la caché local de 60–300 segundos.
- Evidencia actual: [contrato y SQL](features/ECHO_TIER_LIST_01/README.md).

## D-056 — Clasificación exclusiva por Wilson y unidad campeón–rol

- Fecha: 2026-12-10.
- Estado: aceptada por instrucción explícita del PO ECHO-TIER-LIST-02.
- Decisión: Wilson inferior 95 % determina seis tiers con umbrales 54/52/50/48/46,
  sin redondear y sin mínimo de partidas. El Win Rate observado solo informa y
  desempata. ALL omite el filtro de rol; agrupa siempre por campeón y posición
  normalizada. Se retiran campos, controles y estados de elegibilidad y el
  orden alternativo. El orden oficial incluye desempates por ID y rol.
- Razón: experimentar con el modelo conservador solicitado por el PO, manteniendo
  muestras de cada posición separadas y sin introducir otros algoritmos.
- Consecuencias: 1/1 recibe D y 5/5 recibe S+. El corpus no representa a toda la
  población; Wilson no corrige sesgo o dependencia entre observaciones. Cambia el
  contrato HTTP del módulo en Draft. No requiere DDL ni cambios de ingesta.
- Evidencia: [contrato, SQL y pruebas](features/ECHO_TIER_LIST_01/README.md).


## D-057 — Insights por observaciones válidas y rival de línea verificable

- Fecha: 2026-12-10.
- Estado: implementada para revisión del PO en ECHO-CHAMPION-INSIGHTS-01.
- Decisión: compartir contexto, exclusiones y cálculo del resumen con Tier List;
  SQL agrega runas canónicas e inventario deduplicado. Matchups usan solo el
  rival de línea explícito, mismo rol, equipos positivos distintos y resultados
  opuestos. Mostrar tasas observadas <50 %, ordenadas por Wilson superior
  ascendente con tamaño de muestra y desempates estables. Sin mínimo obligatorio.
- Razón: evitar mezclar posiciones, anotaciones de runas, objetos duplicados,
  aliados u oponentes inventados; un límite superior bajo ofrece evidencia más
  conservadora de dificultad que ordenar una derrota aislada por Win Rate bruto.
- Consecuencias: muestras y coberturas por sección pueden ser distintas. No se
  atribuye causalidad ni se afirman counters universales. Vistas existentes no
  aportan todas las dimensiones/validaciones; se reutiliza un prefijo SQL común,
  sin DDL. Catálogos ausentes se degradan a IDs observados. No habilita ingesta,
  Riot API ni exposición pública.
- Evidencia: [Champion Insights](features/ECHO_CHAMPION_INSIGHTS_01/README.md).

## 2026-12-11 — Fuentes y cobertura de equipamiento en Champion Insights

- Estado: implementada para revisión del PO en ECHO-CHAMPION-ITEMS-02.
- Decisión: inicio reconstruido a120s configurable; botas por compra verificable;
  trinkets por uso observado y finales por inventario válido. Cada fuente tiene
  denominador independiente. Se reutilizan reconstrucción y Wilson compartidos.
- Razón: no confundir compras, equipamiento gratuito, popularidad y rendimiento.
- Consecuencias: clasificación por catálogo del parche; grafo de botas y recetas
  terminales conservadores. Se excluyen taxonomías ambiguas y se informa la
  cobertura, sin inventar objetos ni nuevas llamadas Riot. Sin cambios de esquema.
  Ver [decisiones detalladas](features/ECHO_CHAMPION_ITEMS_02/DECISIONS.md).


## ECHO-CHAMPION-SKILL-ORDER-01 — secuencias observadas y preview readonly

- Fecha: 2026-12-18.
- Estado: implementada para revisión del PO; sin merge ni despliegue en 8080.
- Decisión: conservar las posiciones de gasto de puntos, sin equipararlas al
  nivel del campeón. Exigir timeline completo, procedencia y puntos coherentes
  con el nivel final persistido. Separar NORMAL de EVOLVE. Usar perfiles
  explícitos verificados (Lux/Veigar/Yunara, 16.24); demás perfiles insuficientes.
- Selección: moda completa con soporte mínimo 2; si no existe, prefijo real más
  largo repetido. Los denominadores incluyen solo secuencias que alcanzaron el
  horizonte comparado. Prioridad solo desde máximos realmente observados.
- Razón: evitar combinaciones artificiales, sufijos inventados, confusión con
  orden de desbloqueo y penalización de partidas cortas. No afirmar causalidad.
- Consecuencias: Pick Rate es condicional al horizonte; muestras pequeñas y
  supervivencia pueden sesgar la descripción. Las coberturas se conservan en el
  contrato para auditoría. No hay nuevas llamadas Riot ni cambios de esquema.
- Preview: opción PostgreSql.ReadOnly por defecto false. Cuando se activa,
  sesiones Npgsql usan default_transaction_read_only=on, no se registran
  migraciones/retención y se rechaza captura automática. Los demás runtimes no
  cambian. Validado con PostgreSQL aislado y el corpus existente en solo lectura.
- Evidencia: [informe](features/ECHO_CHAMPION_SKILL_ORDER_01/README.md).

## Core Build cronológico de Champion Insights — 2026-12-20

- Estado: implementado en PR 2.
- Decisión: exigir coexistencia de tres objetos finales y conservar el orden de adquisición. El umbral configurable parte de tres observaciones. Agregar los eventos al mismo recorrido SQL del equipamiento.
- Razón: comparar configuraciones reales sin multiplicar participantes ni consultas.
- Consecuencias: una adquisición ambigua pierde cobertura. Las combinaciones sin soporte conservan el fallback individual. [Metodología y mediciones](features/ECHO_CHAMPION_INTELLIGENCE_02_PR2.md).

## Posiciones de compra y elixires en Champion Insights — 2026-12-20

- Estado: implementado en PR 3.
- Decisión: compartir el replay del equipamiento para las posiciones cronológicas e incorporar evidencia de compra de elixires en la consulta existente.
- Razón: conservar denominadores separados y distinguir compras de inventario final.
- Consecuencias: las ventas no renumeran compras pasadas, las mejoras verificables conservan la posición y cada elixir puede aparecer una vez por participante. [Reglas y cobertura](features/ECHO_CHAMPION_INTELLIGENCE_02_PR3.md).

## ECHO-CHAMPION-INTELLIGENCE-02 PR4 — relaciones históricas (2026-12-20)

- Estado: implementado y validado, apilado sobre PR #169; Draft PR #170 con CI amd64/arm64 en verde en `e223e6a`.
- Decisión: un endpoint aislado y diferido entrega matchup y sinergias en el contexto existente. Solo rivales recíprocos directos y aliados con rol inequívoco; sin joins que expongan identidades.
- Estadística: prior Beta k=12 centrado en expectativa de tasas Jeffreys LOO; mínimo 10 observaciones, diferencia relevante 3 pp. UI enseña WR observado; el orden/clasificación usa el posterior y evidencia. Sinergia es asociación descriptiva, no causal.
- Riot: omitir sugerencias de baneo porque la política vigente no permite aplicaciones que dicten decisiones de juego.
- Consecuencias: muchas parejas reales quedan sin clasificar en el corpus actual; no reducir umbrales para llenar tarjetas. Wilson observado al 95%; intervalo de diferencia es aproximación conservadora, no intervalo simultáneo exacto. Sin cambios de esquema.

## ECHO Tier List compacto — Wilson y vistas (2026-12-20)

- Estado: implementado sobre el HEAD del PR #171; sujeto a pruebas, revisión y CI.
- Decisión: aplicar en `TierListStatistics` un filtro inclusivo por `WilsonLower95 >= 25d`, calculado por el motor existente y sin redondeo. La UI consume filas ya filtradas. `includeZeroWins` permanece aceptado temporalmente por compatibilidad, pero no puede ampliar el corte.
- Contrato: el resumen conserva entradas totales, visibles, ocultas bajo el corte Wilson, ocultas sin victorias y partidas del contexto. `availableRoles` deriva de observaciones del mismo contexto para ocultar el selector cuando no hay posiciones de línea.
- UX: tabla ordenable por defecto; grilla por tier conserva el ranking al abrirse. Vista, orden y filtros se incluyen en URL y en el enlace de retorno desde Insights. Win Rate observado y Wilson son métricas distintas. Superar 25 % no garantiza una muestra grande.
- Colas: 480 se etiqueta Swiftplay según el catálogo oficial. El catálogo no contiene 710; el corpus tiene una observación `CLASSIC`, mapa 11, parche `16.22.834.8910`, que no demuestra su nombre. Se conserva fallback localizado por ID.
- Consecuencias: no se borran ni descartan observaciones almacenadas; no hay DDL ni cambios al crawler. La comparación con el parche previo queda pendiente hasta validar cobertura equivalente.
