# Roadmap

Última actualización: 2026-12-09

- [x] F4A.1: TTL sintético, throughput parametrizado, medición por atributos y
  estabilización del alcance del test GC; ver BUILD_INTELLIGENCE_HARDENING.md.
- [x] Compilar y probar checkpoints de modelos, persistencia, estadísticas y API
  en copias aisladas del índice antes de confirmar cada commit local.
- [x] F4B.4: validar DynamoDB Development con datos sintéticos.
- [x] F4C: generar plantilla IAM v5 y diff desde baseline real entregado; preservar recursos, asignaciones y baseline Provisioner; validar CloudFormation, cfn-lint y cuotas IAM.
- [x] F4C: implementar imagen/Compose PKI Docker y probar ciclo efímero completo de CA, CSR, emisión, revocación, CRL, respaldo y recuperación.
- [ ] F4C — deuda técnica aplazada a #155: despliegue administrativo v5 y custodia interactiva de CA; no ejecutar por ahora.
- [ ] F4C — deuda técnica aplazada a #155: aprovisionamiento y pruebas Roles Anywhere; mantener ingesta deshabilitada y #114 bloqueando datos reales.
- [x] F5A — captura integral sintética: diez participantes, relaciones derivadas,
  inventario final, Match-V5 timeline con orden estable, idempotencia global y
  recuperación de detalle/timeline parcial; validado con fixtures y mocks.
- [x] F5A: conexión temporal del backend mediante SSO DataTester y validación
  end-to-end sintética contra DynamoDB Development: diez participantes, cien
  eventos, métricas, recuperación parcial y limpieza por manifiesto. Ver
  [resultados F5A](BUILD_INTELLIGENCE_F5A_RESULTS.md). #114 sigue bloqueando
  ingesta Riot real, backfill y API pública.
- [x] F5B: contrastar #114 con políticas oficiales, preparar solicitud en
  inglés, analizar latencia y costos F5A, y documentar un piloto privado;
  [matriz y guardas](BUILD_INTELLIGENCE_F5A_COMPLIANCE.md).
- [x] F5B: excluir de captura Build Intelligence custom, ARAM, colas ausentes y
  modos no revisados; prueba focalizada con mocks.
- [ ] #114: el PO registra/actualiza el producto y obtiene respuesta de Riot
  sobre diez participantes, timeline, relaciones, publicación y retención;
  confirmar clave adecuada para piloto privado.
- [ ] Antes de ingesta real: aprobar retención y borrado, implementar cupo
  diario durable de 100 Match ID nuevos, localización/borrado por PUUID y
  métricas F5A runtime; verificar atribución Riot visible en toda interfaz
  piloto y minimizar PUUID en respuestas públicas; probar las guardas con
  fixtures.
- [ ] PO autoriza por separado una ventana piloto privada, presupuesto meta
  USD 5/mes y custodia del secreto; mantener backfill y API pública apagados.
- [ ] Aprobar benchmark de timeline agrupado y caché sensible a expiración.

La especificación original en `lol_network_analyzer_spec.md` conserva el detalle. Esta vista registra alcance y evidencia; no convierte ideas futuras en compromisos.

## BUILD-INTEL — primera fase aislada (#114–#120, #134)

- [x] Confirmar `origin/main` (`6b45220`) como base limpia y crear el worktree
  `/tmp/improved-train-build-intel` en `feature/build-intel-dynamodb`, sin tocar
  el checkout UX `release/release-07-rc`.
- [x] Revisar historias, dependencias y políticas Riot: solo histórico/post-
  partida; sin datos de partida activa, desanonimización ni recomendaciones.
- [x] Implementar contratos `build-v1`, versión exacta, parche `major.minor`,
  rol, cola, diez participantes, perks, hechizos, inventario y timeline opcional.
- [x] Preparar repositorio DynamoDB condicional y CloudFormation sin ejecutar
  AWS; persistencia apagada por defecto e idempotencia por `matchId+PUUID`.
- [x] Añadir pruebas focalizadas e integración segura sin AWS; la fase 1 cerró
  con 135 unitarias (2 skips existentes) y 36 integraciones (1 skip existente).
- [ ] Resolver #114, elegir región/cuenta personal y aprobar costos, retención,
  PITR e IAM antes de cualquier stack o ingesta.
- [ ] Conectar persistencia, timeline real, agregados y API en fases autorizadas.

### Fase 2 — integridad local (#117, #118, #119, #134)

- [x] Procesar fixtures sintéticos de timeline con compras, ventas, undo,
  destrucción, transformaciones y upgrades; ordenar determinísticamente,
  separar secuencia neta de inventario final y marcar datos parciales.
- [x] Completar el puerto DynamoDB con idempotencia concurrente, actualización
  de registros incompletos, retries con jitter, fallos parciales, cursor GSI,
  telemetría sin PUUID y límite de tamaño conservador.
- [x] Añadir motor estadístico interno por parche/campeón/rol/cola con objetos,
  runas, hechizos, secuencias, win rate, muestra y Wilson 95%; sin API pública.
- [x] Añadir emulador determinista de operaciones DynamoDB usadas por las
  pruebas y políticas IAM separadas en CloudFormation, sin adjuntarlas.
- [x] Validar contra `amazon/dynamodb-local:2.6.1` en Compose aislado, con tabla
  temporal, GSI, condiciones, concurrencia, paginación y limpieza al finalizar.

### Fase 3 — API histórica y preparación local (#120, #134)

- [x] Publicar contrato interno parametrizado de builds históricas, fail-closed,
  con proveedor de parche abstracto, Wilson 95%, cobertura y estados explícitos.
- [x] Añadir caché segmentada por esquema/parche/campeón/rol/cola/vista/filtros,
  TTL, single-flight, límites y cancelación sin incorporar Redis.
- [x] Documentar OpenAPI, ejemplos sintéticos y estados para Echo UI sin tocar
  frontend ni exponer PUUIDs o registros individuales.
- [x] Validar CloudFormation con cfn-lint aislado, tags por ambiente, SSE, PITR
  parametrizado, Retain y políticas IAM separadas.
- [ ] Resolver #114 y aprobar cuenta/región/costos/retención antes de conectar
  AWS, Riot, ingesta, backfill o activar la API.

### Fase 4A — preparación AWS sin conexión

- [x] Auditar fases 1–3, divergencias, secretos, worktrees y cambios frontend.
- [x] Preparar parámetros dev, perfil personal, ChangeSet, rollback y limpieza
  segura sin ejecutar AWS.
- [x] Documentar estimaciones locales de WRU/RRU, GSI, tamaño, caché y escenarios
  mensuales; distinguirlas de consumo medido en AWS.
- [ ] Instalar/verificar AWS CLI en el entorno personal del PO y confirmar STS
  únicamente después de autorización explícita.
- [ ] Aprovisionar dev solo tras aprobación del PO, #114, cuenta, región,
  presupuesto y retención.

## T04.6 — análisis de partida

- [x] Implementar y fusionar diseño #102 e implementación #103 a main (commits `97b1c20`, `61bf116`).
- [x] Validar Chromium/fixtures 320/390/768/1024/1440, estados parciales/error, sin overflow; [capturas T04.6.2](releases/t04-6-captures/t04-6.2/).
- [x] Tinte azul/coral tenue por equipo y owner dorado independiente.
- [x] CI #73 aprobada en HEAD `57835f1`; 81 pruebas frontend, lint, TypeScript, build y Compose.
- [x] Contraste focalizado mínimo texto 7.62:1, foco 3.06:1; axe dejó color-contrast incompleto, sin certificar WCAG integral.
- [x] `npm audit --omit=dev`: 0 vulnerabilidades de producción; árbol total reportó 16 moderate y 1 high.
- [ ] Evaluación asistiva integral y aceptación visual final de la interfaz en producción.
- [ ] RELEASE-06: despliegue web autorizado por separado, smoke tests y comprobación de rollback; API y Redis no se modifican.
- [ ] Comenzar T04.7 después del cierre de RELEASE-06.

## T04.11 — UX y rango competitivo

- [x] Implementar presentación compacta de perfil, recurrentes e historial conservando cálculos.
- [x] Integrar League-V4 por PUUID como consulta secundaria protegida, con colas Solo/Dúo y Flex y estados sin clasificación/no disponible distintos.
- [x] Validación local:166 pruebas.NET,68 frontend, builds, formato/lint/tipos, Compose y audit producción; capturas en cinco anchos.
- [ ] Verificar CI del PR sobre el HEAD publicado y aprobación del PO.
- [ ] Aprobación visual y autorización posterior de merge/despliegue (fuera de esta tarea).

## T04.3 — design system Cyber Arcade

- [x] Definir tokens semánticos en `apps/web/src/design-system.css`, incluyendo colores, tipografía, spacing, radios, sombras, motion, controles, capas y aliases Tailwind 4.
- [x] Crear primitivas justificadas y desacopladas de API en `apps/web/src/design-system.tsx`.
- [x] Añadir galería ficticia `/design-system`, dinámica y deshabilitada en producción por defecto; habilitación explícita con `ENABLE_DESIGN_SYSTEM_GALLERY=true`.
- [x] Reemplazar valores de color dispersos de `globals.css` por tokens, manteniendo distribución y flujos de las cuatro páginas.
- [x] Probar variantes, teclado, disabled/loading, contenido traducible largo, estados, accesibilidad DOM y gate de producción con Testing Library/JSDOM.
- [ ] Validar visualmente viewports, contraste/foco con browser y tecnologías asistivas; no hubo browser en el entorno y no se afirma certificación WCAG.
- [x] Publicar `feature/t04-3-design-system`; [PR #88](https://github.com/D0kker/improved-train/pull/88) fue posteriormente integrado en la rama T04.2. T04.4 parte del head T04.3 y no duplica el merge commit.
- [ ] Revaluar cinco alertas high de `braces` en el árbol de lint cuando exista una versión compatible; sin degradar Next 16/ESLint.
- Evidencia: `docs/T04_3_DESIGN_SYSTEM.md`. No se han rediseñado Home, dashboard, detalle ni partida activa; se realizan como tareas pequeñas posteriores.

## T04.4 — rediseño de Home y búsqueda

- [x] Rediseñar Home con prioridad de búsqueda usando `SiteHeader`, `Container`, `Card` y `Button`, conservando la región configurada y la ruta de búsqueda actual.
- [x] Hacer configurables por props los textos de Home y formulario, explicar el alcance inicial de cinco partidas y añadir tres pasos sin resultados ficticios ni llamadas adicionales.
- [x] Probar validación/foco, teclado, errores, región, navegación, texto largo, semántica y ausencia de solicitudes extra: 35/35 pruebas DOM aprobadas.
- [x] `npm ci`, lint, type-check, build Next 16.4.2, `docker compose config --quiet`, `git diff --check` y `npm audit --omit=dev` (0 vulnerabilidades de producción).
- [ ] Validación visual con navegador y capturas: no hay Chromium/browser en el entorno; no se declara verificación visual de viewport ni WCAG completa.
- [x] Publicar `feature/t04-4-home-redesign`, fusionar [PR #90](https://github.com/D0kker/improved-train/pull/90) a `main` y desplegar el HEAD `8f27b1f`; web healthy en 8081, smoke checks `/` y `/api/health` 200. Evidencia en `PROJECT_CONTEXT.md`.
- [x] T03.6 — protección integrada en `release/echo-v2` con T04.1–T04.4; pruebas locales y CI #93 aprobados en HEAD `3924478`. Consulte `docs/T03_6_RESOURCE_PROTECTION.md` y `docs/releases/ECHO_RELEASE_02.md`.

## RELEASE-02 — consolidación de main y despliegue

- [x] Integrar T03.6 preservando T04.1–T04.4; [PR #93](https://github.com/D0kker/improved-train/pull/93) merged en `main` mediante `1a8ae443`.
- [x] Desplegar API/web de RELEASE-02; health y smoke checks aprobados, Redis/volumen preservados. Evidencia: [informe RELEASE-02](releases/ECHO_RELEASE_02.md).
- [x] Registrar el despliegue posterior en [PR #94](https://github.com/D0kker/improved-train/pull/94), todavía abierto en esta base `main`; no se incluye ni se integra automáticamente.

## T04.5 — rediseño del dashboard del jugador

- [x] Agrupar identidad, Riot ID/Tag, región y actualización con componentes Cyber Arcade.
- [x] Resumir las cinco partidas iniciales con las métricas existentes, incluido win rate, sin recalcular el resumen al cargar más.
- [x] Hacer del historial el punto central, eliminar la tarjeta duplicada de última partida y mostrar resultados textuales y acción explícita de análisis.
- [x] Preservar estados de cobertura, paginación, cancelación y carga independiente de partida activa.
- [x] Agregar pruebas DOM para identidad, métricas, teclado, estados vacíos, paginación y carga activa; `npm test` 42/42.
- [x] `npm ci`, lint, type-check, build, `npm audit --omit=dev` (0 vulnerabilidades de producción), Compose config y diff-check aprobados.
- [ ] Validación en navegador/capturas y evaluación asistiva: no hay navegador disponible; no se declara validación visual completa ni certificación WCAG.
- Evidencia: [T04.5](T04_5_PLAYER_DASHBOARD.md). Detalle de partida queda para T04.6.

## T04.1 — auditoría UX/UI (solo documentación)

- [x] Aislar desde T03.5 `41ac5ee` en `feature/t04-1-ux-audit`, preservando la sesión paralela T03.6.
- [x] Inventariar las cuatro páginas reales y componentes/estados desde código; distinguir hallazgos confirmados, recomendaciones y validación visual pendiente.
- [x] Documentar copy, distribución, navegación, responsive, accesibilidad, componentes, Cyber Arcade, idiomas y feedback en [T04_1_UX_UI_AUDIT.md](T04_1_UX_UI_AUDIT.md), con prioridades y aceptación por pantalla.
- [ ] Seleccionar con el PO una mejora pequeña del informe para una historia posterior. No se implementó UI, i18n ni feedback; no se ejecutó evaluación en navegador ni se desplegó.

## T04.2 — correcciones UX prioritarias de PROJECT ECHO

- [x] Implementar copy compatible con consultas stateless, región visible, enlaces de retorno explícitos, estados de cobertura/error separados, resumen de cinco partidas iniciales y accesibilidad básica; cambios publicados en la rama `feature/t04-2-ux-corrections` tras las validaciones de cierre.
- [x] Probar con mocks las ventanas completas, parciales, repetidas, fallo temporal y agotamiento; reintenta el mismo offset ante cobertura incompleta para no saltar detalles. Un fallo de detalle permanente no permite avanzar sin riesgo de pérdida; documentado en `T04_2_UX_CORRECTIONS.md`, requiere propuesta coordinada de API.
- [x] Validar interacciones DOM con JSDOM/Testing Library: foco del primer campo inválido, ARIA, teclado, skip link, landmark, paginación y render independiente de partida activa. Contraste, lectores de pantalla y responsive visual quedan pendientes de browser real.
- [x] Cerrar build con `npm ci` y Node 24.18.0 / Next 16.3.3; causa raíz documentada: sandbox bloquea el proceso hijo TypeScript (`EPERM`), mientras el build fuera de esa restricción pasa. `npm test` 28/28, lint, type-check y `docker compose config --quiet` pasan; evidencia en `T04_2_UX_CORRECTIONS.md`.

## T03.5 — API stateless

- [x] Verificar rama base con T01/T02/T03 y aislar implementación en `feature/t03-5-stateless-api`.
- [x] Implementar búsqueda autocontenida de cinco partidas y análisis directo sin búsqueda previa.
- [x] Conservar cinco históricas del owner y tres por otro participante, con objetivo/futuro excluidos y deduplicación.
- [x] Eliminar dependencias EF/Redis/jobs del runtime; preservar regresiones y benchmark en proyecto Legacy.
- [x] Acotar caché/concurrencia/payloads, cancelar operaciones y transportar cobertura parcial explícita.
- [x] Cerrar validación final y registrar pruebas/benchmark en `T03_5_STATELESS_ARCHITECTURE.md` (94 unitarias, 15 integración, 16 frontend; builds/formato/imágenes correctos).
- [x] Publicar rama feature y abrir [PR #83](https://github.com/D0kker/improved-train/pull/83) a main, sin merge ni deploy; código en `3afd6c6` y evidencia documental posterior en el historial de la rama.
- [x] Desplegar T03.5 por autorización separada del PO: API/web saludables en 8081, imágenes verificadas, clave preservada y smoke HTTP sin consumo Riot; evidencia en `PROJECT_CONTEXT.md`.
- [ ] Validar análisis real y comportamiento bajo cuota/carga autorizada; revisar timeout/cuota agregada antes de otro hosting o varias instancias.

Las secciones siguientes conservan hitos históricos. Sus referencias a EF, Redis, corpus compartido, jobs y despliegues anteriores no describen requisitos del runtime T03.5. Ver D-042 y el informe `T03_5_STATELESS_ARCHITECTURE.md`.

## ECHO-1 — enfoque del producto

- [x] Separar jugadores conocidos (`>= 1`) de recurrentes (`>= 2`) sin recrear `PlayerEncounter`.
- [x] Exponer conocidos individuales de cada partida con conteos estrictamente anteriores.
- [x] Priorizar encounters y familiaridad en Home, dashboard y detalle de partida.
- [x] Mantener el grafo funcional como sección secundaria/experimental sin ampliarlo.
- [x] Sustituir la reconstrucción global ordinaria por actualización incremental de parejas afectadas.
- [x] Permitir `CACHE_PROVIDER=memory` sin Redis y conservar `CACHE_PROVIDER=redis` con fallback.
- [x] Añadir métricas de producto ECHO agregadas y de baja cardinalidad.
- [x] Conservar worker y refresh programado sin ampliar sus funcionalidades.
- [x] Mantener `raw_data` y registrar la decisión de retención como pendiente.

## Foundation — completada

- [x] Analizar y preservar la especificación.
- [x] Crear README, arquitectura, decisiones y contexto vivo.
- [x] Preparar configuración de secretos de ejemplo, Git ignore, memoria y skill del agente.
- [x] Inicializar y publicar el repositorio GitHub después de la validación local.

## Sprint 1 — completado localmente

- [x] Verificar versiones soportadas de .NET, Next.js, Node, PostgreSQL y Redis.
- [x] Crear `apps/web`, `apps/api`, `workers/ingestion-worker` e `infrastructure`.
- [x] Añadir Dockerfiles multi-stage y `docker-compose.yml` compatible con ARM64/AMD64.
- [x] Implementar health checks de web, API, worker, PostgreSQL y Redis.
- [x] Configurar EF Core y crear migración para `Player`, `Match` y `MatchParticipant`.
- [x] Crear `IRiotApiClient`, routing configurable e implementación de `GetAccountByRiotId`.
- [x] Añadir pruebas unitarias/integración sin llamadas reales a Riot.
- [x] Verificar `docker compose up -d` por `38080` y documentar resultados observables.

## Sprint 2 — completado localmente

- [x] Implementar `GetMatchIds` y `GetMatch`.
- [x] Persistir raw JSONB y datos normalizados.
- [x] Deduplicar partidas y participantes.
- [x] Añadir pruebas de cliente, servicio y endpoint con HTTP simulado.

## Sprint 3 — completado localmente

- [x] S3-001: persistir `PlayerEncounter` dirigido con constraint anti-autorrelación, clave compuesta e índice de ranking.
- [x] S3-002: reconstruir encounters de forma determinista, transaccional e idempotente.
- [x] S3-003: exponer summary y repeated players; filtrar repetidos con dos o más encuentros.
- [x] S3-004: exponer historial paginado y detalle por Riot match ID.
- [x] S3-005: integrar summary, encounters e historial sin exponer raw JSON.
- [x] S3-006: crear búsqueda y flujo visual síncrono acotado a 20 hasta los jobs de Sprint 6.
- [x] S3-007: crear vistas responsive de repetidos, historial y detalle con estados de carga/error/vacío.

## Sprint 4 — completado

- [x] S4-001: persistir parejas canónicas `PlayerRelationship` con constraints, FKs e índices por ambos jugadores.
- [x] S4-002: calcular score 0–100 configurable y niveles `LOW`, `MEDIUM`, `HIGH`, `VERY_HIGH` explicables, no probabilísticos.
- [x] S4-003: reconstruir relaciones globales de forma transaccional e idempotente, con lectura/escritura por lotes y sin llamadas a Riot.
- [x] S4-004: detectar únicamente `possible premade`/`likely premade` con evidencia mínima configurable.
- [x] S4-005: exponer `/api/v1/players/{puuid}/relationships` paginado y explicable.
- [x] S4-006: crear vista accesible de relaciones y posibles premades.

## Sprint 5 — completado

- [x] S5-001: cerrar la historia padre de grafo, grupos y familiaridad.
- [x] S5-002: calcular familiaridad con orden `(occurred_at, riot_match_id)`, solo historial anterior y denominador auditable.
- [x] S5-003: detectar grupos canónicos máximos de 3–5 sin subgrupos redundantes ni explosión combinatoria.
- [x] S5-004: exponer red ego `/api/v1/players/{puuid}/network` con límites, truncation metadata y orden estable.
- [x] S5-005: crear grafo progresivo con alternativa tabular funcional y accesible.
- [x] S5-006: mostrar familiaridad y grupos usando evidencia anterior y participantes visibles.
  - [x] Mostrar posibles premades de 2–5 jugadores en el detalle, con etiqueta prudente, código textual y color por grupo.
  - [x] Enlazar cada Riot ID visible del detalle y de la leyenda de grupos con su perfil; datos incompletos permanecen como texto.
  - [x] Integrar familiaridad histórica contextual y sus estados de evidencia.
- [x] S5-007: perfil relacionado con resumen local; navegación sin sincronización automática y con estado de frescura.

## Sprint 6 — completado localmente

- [x] S6-001: formalizar jobs persistentes.
  - [x] Definir contrato durable, migración PostgreSQL y endpoints `POST /players/{puuid}/analysis` / `GET /jobs/{jobId}`.
  - [x] Implementar claim/transiciones del worker, progreso, error seguro, cancelación y recuperación tras reinicio.
- [x] S6-002: excluir solicitudes activas equivalentes mediante índice parcial PostgreSQL y retorno idempotente del job existente.
- [x] S6-003: sincronizar incrementalmente en páginas, reutilizar matches globales y reconstruir agregados; el caso 190/200 descarga 10 detalles.
- [x] S6-004: centralizar concurrencia Riot por proceso/routing, respetar `Retry-After`, aplicar backoff acotado y cancelación cooperativa con HTTP simulado.
- [x] S6-005: abstraer caché Redis/memoria, TTL configurable e invalidación de resumen al completar o sincronizar.
- [x] S6-006: refresh programado opt-in con frecuencia configurable, claim durable sin solapes y desactivación segura.
- [x] S6-007: instrumentar logs seguros y métricas agregadas de requests, Riot/429, ingesta, caché y jobs sin identificadores ni payloads.
- [x] S6-008: verificar reinicio, deduplicación, 429, Redis caído y consultas reales; documentar planes y runbook reproducible.

## T02 — estabilización InMemory y AnalysisJobs

- [x] Procesar jobs de la API con cola acotada y `BackgroundService` en el mismo proceso.
- [x] Eliminar operaciones de actualización masiva incompatibles con el proveedor InMemory y serializar transiciones de estado.
- [x] Documentar la limitación de instancia única y pérdida de jobs al reiniciar.
- [ ] Evolucionar a coordinación compartida únicamente junto con una decisión explícita de persistencia durable.

## T03 — estadísticas y familiaridad

- [x] Validar resumen, encuentros y familiaridad con fixtures InMemory completos, repetidos y parciales; 75 pruebas unitarias, 21 de integración y 14 frontend aprobadas. Evidencia en `docs/T03_STATISTICS_AUDIT.md`.

## Sprint 7 — planificado

- [ ] S7-001: cumplimiento Riot y revisión actual de registro, acceso Production, monetización transformativa y canales de solicitudes de eliminación.
  - [x] Crear matriz inicial con fuentes oficiales verificadas el 2026-08-31.
  - [ ] Obtener registro/auditoría y acceso Production antes de abrir el producto.
- [ ] S7-002: inventario, retención, eliminación y exportación de datos.
  - [x] Crear inventario técnico inicial y límites de logging/exposición.
  - [ ] Aprobar periodos, contacto y proceso operativo antes de publicar.
- [ ] S7-003: Privacy Policy, Terms y disclaimer antes de publicación.
- [ ] Threat model, secretos de runtime, rate limiting propio, validación, errores seguros, headers/CORS/CSP, contenedores no-root y escaneo de dependencias.
  - [x] Documentar threat model, política CORS/proxy y respuesta ante compromiso de key.
  - [x] Añadir headers defensivos, límite de cuerpo y backpressure concurrente; verificar contenedores de aplicación no-root.
  - [ ] Añadir límite por cliente en el borde confiable y escaneo reproducible de dependencias/imágenes.
- [ ] HTTPS, superficie privada de PostgreSQL/Redis, backups probados y runbook de incidentes.
- [ ] Indexación, incident response y auditoría go/no-go de V1.
- [ ] S7-010: evaluar el crédito Azure como staging opcional, con coste acotado y sin duplicar GitHub ni migrar el MVP prematuramente.

## Sprint 8 — creado y refinado

- [ ] S8-001: cerrar la historia padre de insights históricos.
- [ ] S8-002: construir historial canónico y evolución temporal entre dos jugadores.
- [ ] S8-003: calcular `most seen`, `best teammate` y `nemesis` con evidencia mínima configurable.
- [ ] S8-004: exponer contratos paginados y acotados de relación e insights.
- [ ] S8-005: crear UI accesible de historial, tendencias e insights.
- [ ] S8-006: generar tarjeta compartible bajo demanda, sin publicación automática ni IDs internos.
- [x] S8-007: incorporar íconos oficiales de campeón con Data Dragon, proxy/caché acotados y fallback accesible; profile icon espera un contrato que aporte el dato.

## Sprint 9 — beta privada multi-región

- [ ] S9-001: cerrar la historia padre de beta privada controlada.
- [ ] S9-002: resolver región y onboarding internacional sin duplicar identidades.
- [ ] S9-003: localizar la experiencia en español e inglés.
- [ ] S9-004: incorporar feedback y analítica respetuosos de privacidad.
- [ ] S9-005: validar capacidad, cuotas, backpressure y degradación.
- [ ] S9-006: controlar acceso y abuso durante la beta.
- [ ] S9-007: ejecutar go/no-go, aprendizaje, soporte y rollback de beta.

## Sprint 10 — lanzamiento público sostenible

- [ ] S10-001: cerrar la historia padre de lanzamiento público.
- [ ] S10-002: diseñar dominio, rollout, presupuesto y rollback.
- [ ] S10-003: evaluar publicidad compatible, consentida y no invasiva.
- [ ] S10-004: medir costes e Infrastructure Coverage Ratio.
- [ ] S10-005: validar propuesta Premium sin integrar pagos.
- [ ] S10-006: implementar indexación pública controlada.
- [ ] S10-007: ejecutar auditoría final y mantener NO-GO ante cualquier P0.

## Experiencia futura — fuera de los sprints activos

- [ ] UX-001/#82: reevaluar con feedback si el grafo debe mejorarse, simplificarse, ocultarse o eliminarse. Mientras tanto permanece funcional y no recibe inversión adicional.

## Investigación revisada

- [x] GM-02: investigación contrastada; requisitos confirmables se trasladaron a Sprint 7 y se descartaron plazos/afirmaciones sin fuente oficial suficiente.
- [x] GM-03: refinamiento aplicado selectivamente; rendimiento/operación permanece en Sprint 6, seguridad/privacidad en Sprint 7 y monetización después del go/no-go público.
- [x] GM-04: rate limiting revisado; confirma límites por routing, `429`/`Retry-After`, concurrencia y cancelación ya implementados. No se añade Polly ni coordinación distribuida fuera del alcance actual.
- [x] GM-05: caché revisada; confirma Redis opcional, fallback en memoria, TTL/invalidation y hash de PUUID ya implementados. No se sustituye la abstracción actual por HybridCache sin necesidad medida.
- [x] GM-06: refresh revisado; confirma opt-in, límites, claim durable y exclusión de jobs ya implementados. Jitter/circuit breaker quedan como mejoras futuras sujetas a una historia y medición explícitas.
- [x] GM-07: observabilidad revisada; confirma métricas agregadas, logs redactados y health aislado ya publicados. No se incorpora exporter/SaaS ni metas de coste sin necesidad operativa.
- [x] GM-08: resiliencia revisada; confirma pruebas de worker, 429, Redis y `EXPLAIN ANALYZE` ya realizadas. No se crean índices nuevos sin medición sobre consulta representativa.
- [x] GM-09: auditoría Riot revisada; se conserva post-partida, inferencia prudente y go/no-go. Se rechazan como no verificadas un SLA de 24 h y un webhook concreto; se crea S7-011 para custom matches/opt-in.
- [x] GM-10: threat model revisado; requisitos útiles permanecen en S7-002/S7-004 sin inventar retención, asesoría legal ni endpoint de borrado.
- [x] GM-11: continuidad revisada; refina S7-005–S7-008 con HTTPS, red privada, backups restaurables e incidentes, sin desplegar ni añadir Caddy todavía.
- [x] GM-12: diseño ARC-001 revisado; sirve como punto de partida reproducible sin autorizar prototipo Go, umbrales rígidos ni migración.

## Arquitectura

- [ ] Ejecutar `ARC-001`, benchmark reproducible .NET frente a Go en ARM64; el corpus, métricas y decisión final no se infieren de una sola investigación.

## Antes de una V1 pública

- [ ] Obtener el nivel de acceso Riot apropiado y registrar el producto.
- [ ] Revisar políticas, privacidad, términos, disclaimer, HTTPS, seguridad, backups y observabilidad.
- [ ] Decidir licencia, dominio e indexación pública.

## T04.10 — dashboard competitivo

- [x] Cabecera 60/40, partida activa independiente, rendimiento sobre muestra cargada, filtros y detalles locales; documentación en [T04.10](T04_10_COMPETITIVE_DASHBOARD.md).
- [x] Relaciones con ventanas solapadas y partidas compartidas implementadas en T04.10.1, integrado mediante #98 en T04.10; aún pendiente de release a main.
- [x] Validación visual automatizada en navegador con fixtures y capturas (T04.10.2).
- [ ] Aprobación visual del PO y evaluación asistiva/contraste manual pendiente.

## T04.10.1 — evidencia por partida

- Contratos aditivos de icono histórico y participantes ligeros implementados en la rama hija de T04.10; validación y publicación registradas en [informe](T04_10_1_DASHBOARD_DATA_CONTRACTS.md).
- La integración en T04.10 se realizó mediante #98; main y despliegue siguen pendientes de decisión del PO.


## RELEASE-04 — preparación

- [x] Integrar solo #98 en T04.10, validar ambas tareas y documentar compatibilidad API/web, seguridad y rollback.
- [x] Repetir 130 pruebas .NET, 55 frontend y matriz DOM 4/4; builds, tipos, lint, formato, audit producción y Compose aprobados.
- [x] T04.10.2: recorrido real de navegador en 320/390/768/1024/1440 con fixtures y 16 capturas; ver [plan](releases/ECHO_RELEASE_04_PLAN.md).
- [ ] Aprobación visual del PO; contraste inconcluso de axe/evaluación asistiva y assets reales pendientes. PR #97 permanece Draft.
- [ ] Autorización de merge de #97 y despliegue de API/web; ninguna de estas acciones se ejecuta en esta preparación.


## T04.10.3 — refinamiento visual

- [x] Cabecera compacta 60/40, icono histórico grande, región corta y fecha española; lógica de consultas intacta.
- [x] Métricas equilibradas, cifras sin saltos en tablet y campeones horizontales; pruebas y capturas en [informe](T04_10_3_DASHBOARD_VISUAL_REFINEMENT.md).
- [x] Propuesta documental de publicidad, sin integración ni slots.
- [ ] Aprobación visual del PO y revisión manual/asistiva; #97 sigue Draft.
- [ ] Futuro release autorizado: reconstruir web desde el SHA aprobado; imagen b551f43 no contiene este refinamiento.
- [ ] Publicidad futura (baja prioridad): un emplazamiento reversible, condicionado a aprobación Riot/producto y proveedor; reserva responsive, rotulado, consentimiento aplicable y medición CLS. Criterios y límites en [propuesta](T04_10_3_AD_PLACEMENT_PROPOSAL.md); no habilitar anuncios por esta tarea.

## Mantenimiento detectado en T04.11

- [ ] **P1 — Zod transitivo de desarrollo:** revisar GHSA-mrhx-c7xc-m3w5 y actualización compatible a versión corregida (4.6.6+). Alcance: lockfile/toolchain frontend; aceptación: audit completo sin ese aviso y pruebas/lint/tipos/build aprobados. Depende de revisar el consumidor transitivo; sin cambios mayores, `audit fix --force` ni ampliación funcional. Producción actualmente conserva cero vulnerabilidades.
