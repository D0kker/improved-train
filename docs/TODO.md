## ECHO-CHAMPION-SKILL-ORDER-01

- [x] Auditar eventos, procedencia, nivel final, cobertura e índices mediante SQL de solo lectura.
- [x] Reconstruir secuencias reales, deduplicación, censura de partidas cortas y prioridad por máximos observados.
- [x] Contrato skillOrder aditivo, consulta parametrizada y caché/pool existentes; sin migraciones.
- [x] Matriz Echo Q/W/E/R, tooltips, móvil con scroll local y columna fija; ES/EN/PT-BR.
- [x] Eliminar pie de runas conservando métricas y resto de secciones.
- [x] Pruebas .NET/PostgreSQL/frontend, formato/build y 48 combinaciones Chromium.
- [x] Preview privado readonly en 18145/18146; paridad SQL/API para Lux, Veigar, Yunara.
- [ ] Revisión del PO. CI: consultar checks del SHA final del Draft PR.
- Alcance limitado a perfiles/parche verificados; otros muestran datos insuficientes.
- Evidencia: [Skill Order](features/ECHO_CHAMPION_SKILL_ORDER_01/README.md).

## ECHO-CHAMPION-INSIGHTS-01

- [x] Rama/worktree aislados desde Tier List; API PostgreSQL de lectura y resumen compartido.
- [x] Runas normalizadas, objetos deduplicados, rivales verificables y coberturas independientes.
- [x] Navegación accesible con contexto/retorno y ficha Echo ES/EN/PT-BR.
- [x] Fixtures SQL de lectura, pruebas .NET/frontend, builds y preview aislado.
- [x] Evidencia visual en seis resoluciones, navegación de teclado y contexto preservado.
- [x] PR Draft apilado [#160](https://github.com/D0kker/improved-train/pull/160) abierto para revisión del PO.
- [ ] Checks remotos: consultar estado de CI en #160.
- [ ] Revisión del PO; sin merge ni despliegue compartido.
- Evidencia: [Champion Insights](features/ECHO_CHAMPION_INSIGHTS_01/README.md).

## ECHO-TIER-LIST-02 — Champion Intelligence

- [x] API PostgreSQL de lectura, contexto por parche/cola/región, rol y combinaciones campeón–rol con ALL.
- [x] Wilson compartido con muestra grande, tiers y orden por Wilson sin redondear, ceros y resumen íntegro.
- [x] Ruta /tier-list, navegación Echo, filtros URL, búsqueda, ES/EN/PT-BR y estados accesibles.
- [x] Pruebas frontend/.NET/SQL, builds, lint, tipos, formato y seis resoluciones Chromium.
- [x] Preview aislado loopback 18095/18096, sin tocar despliegues ni DDL.
- [ ] Revisión del PO; Draft PR no equivale a aprobación ni merge.
- Evidencia y posibles mejoras futuras: [ECHO-TIER-LIST-01](features/ECHO_TIER_LIST_01/README.md).

## Build Intelligence — captura automática (2026-12-09)

- [x] Conectar GET detalle y POST análisis exclusivamente al objetivo, sin captura de listas.
- [x] Cola durable acotada, worker, recuperación, reintentos y aislamiento de fallos históricos.
- [x] Extender campos evaluados, cupo atómico100/día e índice/borrado por PUUID sin Scan.
- [x] Validar Release, pruebas focalizadas, DynamoDB Local y Development sintético con limpieza; costos/evidencia en [informe](BUILD_INTELLIGENCE_AUTO_CAPTURE.md).
- [ ] Resolver #114, retención/atribución/registro, autorización PO y operación del volumen privado antes de activar datos reales.
- [ ] Inventariar registros legacy sin índice PUUID para cobertura de borrado completa; no se realiza un Scan ni migración implícita.

## BUILD-INTEL — integración a main

- [x] Incorporar `origin/main` sin perder Echo UI; conservar la captura integral
  de diez participantes y las flags de ingesta real apagadas.
- [x] Validar Release, suites backend, DynamoDB Local, frontend completo,
  Compose y `git diff --check` en la rama integrada.
- [ ] Confirmar PR y checks obligatorios antes de fusionar a main.
- [ ] Registrar SHA final de main y actualizar #155; #114 y F5B siguen abiertos.

## RELEASE-09 — cierre visual aprobado por el PO

- [x] Aprobación visual de UX-02/03/04 y autorización de integración; frontend aprobado como base, mejoras menores pendientes.
- [x] Integrar UX-02 mediante #154 conservando ancestry.
- [x] Reorientar #156 a main y comprobar que solo añade UX-03/04 y documentación de cierre.
- [ ] Verificar SUCCESS de web/.NET/containers del HEAD final y fusionar #156; su merge commit será la línea base RELEASE-09.
- [ ] Resolver el HTTP 403 de Riot Account-V1 y validar las funcionalidades con datos reales en una historia posterior.
- [ ] Continuar historias funcionales desde origin/main actualizado en worktrees independientes.

## ECHO-MATCH-UX-04 — compactación estructural y alineación

- [x] Basar la rama nueva en UX-03 `275d4b0` y verificar ancestry de UX-02/main.
- [x] Medir Home/Match antes, identificar causas en shell/gaps y aislar los estilos de fila de los `<li>` internos de inventario.
- [x] Integrar retorno y resumen; distribuir identidad, inventario y KDA con Grid responsive, conservando `MatchInventory`.
- [x] Ejecutar frontend 134/134, lint, type-check, build, Prettier dirigido y diff-check.
- [x] Validar Chromium en 1672/1440/1366/1024/768/390 px, accesibilidad por teclado/touch, tooltips, historial expandido, overflow y targets. Capturas: [ECHO-MATCH-UX-04](design/ECHO_MATCH_UX_04/README.md).
- [x] Construir imagen `echo-match-ux-04-web:75cd505`, actualizar únicamente sandbox 8082 y verificar SHA, health 200, composición visual y rollback; conservar UX-03 detenido.
- [ ] Revisión y aprobación visual del PO; no fusionar a main antes de la aprobación.

## ECHO-MATCH-UX-02 — detalle de partida e inventarios

- [x] Basar rama/worktree aislados en `origin/main` `196cd707` y conservar los demás worktrees y stashes.
- [x] Unificar el detalle con Echo, diez inventarios Match-V5, roles históricos, relaciones accesibles e i18n.
- [x] Validar 134 pruebas frontend, lint, type-check, build; .NET 153 unitarias (2 omitidas), 51 integración (1 omitida), build API y diff-check.
- [x] Capturar fixtures sintéticos y comprobar 1672/1440/1366/1024/768/390 px; evidencia: [capturas](design/ECHO_MATCH_UX_02/README.md).
- [x] Publicar la rama y abrir PR #154 Draft hacia main; checks `dotnet`, `web` y `containers` aprobados.
- [x] Desplegar commit `612f321` al sandbox 8082 para revisión visual, conservando contenedor/imágenes anteriores y rollback.
- [ ] Obtener revisión/aprobación del PO; no fusionar.

## ECHO-MATCH-UX-03 — compactación del detalle

- [x] Crear worktree `feature/echo-match-ux-03` desde el head remoto de UX-02 `612f321`, conservando worktrees y stash.
- [x] Reducir el espacio superior y la altura/gaps de filas sin alterar inventario, tooltips, relaciones ni targets accesibles.
- [x] Ejecutar 134 pruebas, lint, type-check, build, Prettier dirigido (CSS/README) y diff-check.
- [x] Validar Chromium 1672/1440/1366/1024/768/390 con fixtures, sin overflow ni solapamientos; capturas: [UX-03](design/ECHO_MATCH_UX_03/README.md).
- [ ] Revisar visualmente con el PO y decidir publicación/preview compartido. No se actualizó 8082.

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

## RELEASE-07 — Home final

- [x] Consolidar el Home aprobado en una rama y worktree separados.
- [x] Preservar los cambios originales y excluir infraestructura/DynamoDB.
- [ ] Completar pruebas y checks del PR antes de fusionar a main.
- [ ] Registrar SHA y estado final de la integración en el informe de release.

Última actualización: 2026-11-04

La especificación original en `lol_network_analyzer_spec.md` conserva el detalle. Esta vista registra alcance y evidencia; no convierte ideas futuras en compromisos.

## UX-MATCH-HISTORY-01

- [ ] Revisar visualmente inventario, tooltips y filas a tamaños móvil, tablet y escritorio; integrar y actualizar frontend y backend de preview únicamente con autorización.

## Perfil — jugadores coincidentes

- [ ] Revisar visualmente y con tecnología asistiva las tarjetas, contadores y tooltips en móvil, tablet y escritorio en la preview actualizada.

## RELEASE-07-RC

- [x] Respaldar y reconciliar cambios locales de INTEGRATION-02 y UX-LIVE-01 en worktree persistente.
- [x] Actualizar Next a 16.4.5 y pasar audit producción, 98 pruebas frontend, lint y tipos.
- [ ] Resolver espacio libre, completar build web, controles .NET y build de contenedores de CI.
- [ ] Revisar visualmente 390/768/1440, preparar preview aislado con API simulada y obtener aprobación explícita antes de publicar o desplegar.

## INTEGRATION-02 — reconciliación aislada

- [x] Conservar trabajo local y reconciliar UX-MATCH-01 y UX-PLAYER-01 sobre #108 sin duplicar relaciones ni perder i18n.
- [x] Ejecutar 44 pruebas focalizadas, lint de archivos afectados y type-check.
- [ ] Verificar visualmente 390/768/1440 con nombres largos y los tres idiomas.
- [x] Ejecutar build frontend; terminó correctamente sin desactivar controles.
- [ ] Resolver aceptación de las insignias de UX-MATCH-01 frente a los estados inline de #108 y completar preparación para PR; no publicar ni fusionar sin instrucción.
- [ ] Evaluar Next 16.4.5 o posterior compatible y exposición de los avisos 2026-11; no cambiar dependencias sin autorización.

## T04.7.3 / RELEASE-07 — candidata integrada

- [x] Integrar PR #106 (i18n) y #107 (relaciones inline) en `integration/t04-7-2-i18n-relationships`, manteniendo los commits fuente y resolviendo vistas/docs compartidas.
- [x] Localizar grupos, historial con owner, estados de evidencia y plurales en ES/EN/PT-BR; preservar K/D/A y semántica backend.
- [x] Repetir `npm ci --offline`, 94/94 tests, lint, TypeScript, build, audit producción cero, Compose y Prettier dirigido.
- [x] Chromium con fixtures: Home/dashboard/análisis/partida activa en 390/768/1440 y análisis 320/1024; selector, persistencia, recarga, fallback, parcial, vacío, error/reintento, nombres largos y solapamientos sin overflow ni solicitudes externas inesperadas.
- [x] Documentar contraste focalizado, capturas vigentes, compatibilidad web/API, plan de despliegue web-only y referencia de rollback RELEASE-06.
- [x] Publicar rama y PR integrado [#108](https://github.com/D0kker/improved-train/pull/108) en Draft hacia main; esperar CI del HEAD final.
- [ ] Revisar CI final y obtener aprobación del PO; no fusionar ni desplegar sin autorización.
- Evidencia: [T04.7.2](T04_7_2_INTEGRATION_REPORT.md), [capturas](releases/t04-7-2-captures/README.md), [plan RELEASE-07](releases/ECHO_RELEASE_07_PLAN.md).

## T04.7 — internacionalización

- [x] Crear `feature/t04-7-i18n` desde `origin/main` sin modificar otros worktrees.
- [x] Integrar locale ES/EN/PT-BR, selector accesible y preferencia persistente en cookie con negociación de idioma del navegador.
- [x] Traducir las rutas activas y mensajes compartidos; conservar nombres/IDs de Riot y la semántica prudente de coincidencias.
- [x] Añadir formatos regionales y pruebas de negociación, cookie, selector, plurales, formatos y paridad de catálogos.
- [x] Validar instalación limpia (`npm ci --offline` por DNS), 88/88 tests, lint, TypeScript, build, audit producción cero, Compose, diff-check y formato dirigido de los archivos modificados.
- [x] Validar visualmente los tres idiomas a 390/768/1440 px con Chromium y fixtures sintéticos en la rama integrada.
- [x] Publicar `feature/t04-7-i18n` y abrir PR #106 en Draft a main; CI `41781834674` aprobada. PR #106 sigue Draft/original y no debe fusionarse además del PR integrado.
- Evidencia y límites: [T04.7](T04_7_INTERNATIONALIZATION.md).

## T04.6.4 — relaciones visibles en equipos

- [x] Mostrar grupos del contrato y conteos de pareja relativos al owner con cobertura explícita.
- [x] Validar 86 pruebas, lint, tipos, build, audit producción y Compose; capturas sintéticas sin overflow en cinco anchos.
- [x] Revisión focalizada de contraste y captura en la rama integrada; axe sigue incompleto y no se declara conformidad WCAG integral.
- [ ] Aprobación visual del PO e integración final; PR #107 continúa abierto como origen, no fusionar además del PR integrado.


## T04.6 — análisis de partida

- [x] Implementar y fusionar diseño #102 e implementación #103 a main (commits `97b1c20`, `61bf116`).
- [x] Validar Chromium/fixtures 320/390/768/1024/1440, estados parciales/error, sin overflow; [capturas T04.6.2](releases/t04-6-captures/t04-6.2/).
- [x] Tinte azul/coral tenue por equipo y owner dorado independiente.
- [x] CI #73 aprobada en HEAD `57835f1`; 81 pruebas frontend, lint, TypeScript, build y Compose.
- [x] Contraste focalizado mínimo texto 7.62:1, foco 3.06:1; axe dejó color-contrast incompleto, sin certificar WCAG integral.
- [x] `npm audit --omit=dev`: 0 vulnerabilidades de producción; árbol total reportó 16 moderate y 1 high.
- [ ] Evaluación asistiva integral y aceptación visual final de la interfaz en producción.
- [x] RELEASE-06 desplegada según el registro documental del PR #105; API RELEASE-05 y Redis permanecieron intactos. La integración de ese registro documental sigue pendiente.
- [x] Iniciar T04.7 después del cierre de RELEASE-06; su ejecución está registrada en la sección T04.7 de este roadmap.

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

## ECHO-HOME-FIX (2026-12-09)

- [x] Encabezado con altura intrínseca y grupos responsive; Spectator con PUUID directo y pruebas simuladas.
- [ ] Revisión del PO de capturas y Draft; confirmar partida real y plataforma cuando la credencial permita Account-V1 (403 actual).

## BUILD-INTEL — PostgreSQL local 8082 (2026-12-10)

- [x] Crear rama nueva sobre `origin/main` y conservar los commits locales de captura automática.
- [x] Añadir proveedor Npgsql, migraciones versionadas, esquema relacional/JSONB, cuota serializada, idempotencia, recuperación de cola y retención local.
- [x] Configurar PostgreSQL 18.7 en red interna con volumen persistente, credenciales temporales fuera de Git y scripts de backup/restore.
- [x] Añadir y ejecutar pruebas PostgreSQL sintéticas: diez participantes, runas, inventario, timeline, deduplicación, relaciones y reanudación de cola.
- [x] Mantener DynamoDB, AWS/STS, ingesta Riot real, backfill y API histórica pública fuera del runtime activo.
- [x] Desplegar API únicamente en 8082 como `build-intel-api:f45bfaa`; verificar health/readiness, frontend LAN, PostgreSQL, volumen de cola, flags y ambientes restantes.
- [x] Dejar fixture sintética PostgreSQL para inspección; verificar escritura, deduplicación, recuperación y backup.
- [x] Actualizar #155 con evidencia final y registrar el commit local; sin push ni merge.
- [ ] Mantener captura real apagada hasta revisar requisitos de uso Riot y contar con autorización expresa.

## Build Intelligence PostgreSQL — Timeline 8082 (2026-12-10)

- [x] Verificar Detail/Timeline desde .NET en contenedor con secreto activo.
- [x] Corregir eventos de sistema participantId=0 y límite de cuerpo Timeline.
- [x] Recuperar 13 timelines reales, sin duplicados; cola pendiente cero.
- [x] Preservar frames/posición y consultar ledger con undo, recetas e inventario.
- [x] Validar migración 005, pruebas aisladas y despliegue exclusivo 8082.

## ECHO-CHAMPION-ITEMS-02

- [x] Investigar corpus/catálogos y documentar reglas antes del SQL definitivo.
- [x] Equipamiento2/2/3/8, denominadores separados, reconstrucción y cantidades.
- [x] UI ES/EN/PT-BR, compatibilidad y pruebas backend/frontend/SQL.
- [x] Preview solo lectura, EXPLAIN y seis resoluciones con capturas.
- [ ] Revisión del Product Owner mediante PR Draft apilado; sin despliegue compartido.

## ECHO-CHAMPION-INTELLIGENCE-02 — PR 4

- [x] Auditar cobertura SQL de rivales/aliados en modo solo lectura y documentar snapshot.
- [x] Implementar API separada, cálculo regularizado, UI de matchup/sinergia y pruebas SQL aisladas.
- [x] Validación local (unitarias, frontend, build, SQL readonly) y Chromium: 120 combinaciones de viewport/campeón/locale sin overflow; medición 30× intercalada documentada.
- [x] Preview privado readonly en 18092/18093 con capturas sintéticas de interfaz.
- [x] Publicar rama y Draft PR apilado sobre #169; preview privado readonly y CI amd64/arm64 verde.
- [ ] Revisar PO; no mergear ni desplegar en ambientes compartidos.

## ECHO-CHAMPION-INTELLIGENCE-02 — PR 5

- [x] Habilitar y ejecutar integración PostgreSQL de PR #170 sobre base aislada; corregir SQL ambiguo y repetir sin skips.
- [x] Añadir opciones de filtros reales por campeón/contexto, sincronización con URL y navegación interna localizada.
- [x] Confirmar en lectura que ARAM 450 no dispone de roles de línea y no inventarlos; no habilitar colas fuera de datos observados.
- [x] Validar .NET/frontend, lint, tipos, build y formato tocado; Chromium en 8 viewports × 3 idiomas y preview privado readonly 18097/18098.
- [x] Publicar Draft PR #171 apilado en #170; CI web, .NET, contenedores amd64 y arm64 verde.
- [ ] PO review; no mergear ni desplegar a 8080.

## Champion Tier List compacto — 2026-12-20

- [x] Aplicar el corte inclusivo Wilson inferior 95 % ≥25 en la capa compartida de la API, sin redondear.
- [x] Crear tabla y grilla con ordenación común, filtros dinámicos y vuelta a Insights con URL preservada.
- [x] Etiquetar 480 Swiftplay y conservar fallback para 710 no verificada; no cambiar queueId ni partidas.
- [x] Confirmar por SQL readonly 445 entradas, 169 visibles y 276 bajo corte en 16.24/420/la1; el corpus siguió creciendo y tras el despliegue la API reportó 449/171/278 y 707 partidas.
- [x] Ejecutar lint, type-check, build, 196 pruebas frontend, .NET Release/295 unitarias/25 integraciones y formato dirigido; CI amd64/arm64 verde en el commit de código `aeef6de`.
- [x] Validar Chromium en las 8 resoluciones, ES/EN/PT-BR y ambas vistas; 48 combinaciones sin overflow. Capturas antes/después en `/data/projects/echo-champion-tier-list-captures`.
- [x] Publicar Draft PR #172 apilado sobre #171; desplegar en 8080 únicamente web y statistics-api de Tier List, preservando crawler, base, router y los demás ambientes.
- [ ] Comparación con parche previo pendiente hasta verificar cobertura comparable.
