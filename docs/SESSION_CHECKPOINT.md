# Checkpoint de sesión — BOOTSTRAP-01

Fecha: 2026-11-30

## Checkout
- Rama: `main`
- HEAD: `6b452208a3aa0ed9b8ea7a94fe51b7ca32cd50bb`
- Worktree: siete archivos modificados, sin archivos nuevos antes de este checkpoint; todo el trabajo permanece sin commit.

## Cambios locales
- `apps/web/app/match/[matchId]/match-detail-view.tsx`: enlace del campeón y nombre, insignias derivadas de evidencia disponible y fallback no interactivo sin perfil.
- `apps/web/src/competitive-sections.tsx` y `apps/web/app/globals.css`: encabezado del perfil estirado, tarjeta de sesión compacta/responsive y separación de 24 px para el grid de rendimiento.
- `apps/web/tests/match-detail.test.tsx` y `apps/web/tests/components.test.tsx`: cobertura DOM asociada a UX-MATCH-01 y UX-PLAYER-01.
- `docs/PROJECT_CONTEXT.md` y `docs/TODO.md`: resultados y pendientes de ambas historias.

## Estado de historias
- UX-MATCH-01: implementación local presente; pruebas frontend 82/82, lint y type-check aprobados. El build consta como completado tras reintento con advertencia de vulnerabilidad de Next 16.4.2. Validación visual/asistiva en navegador pendiente.
- UX-PLAYER-01: implementación local presente; pruebas dirigidas 2/2, suite frontend 82/82, lint, type-check, formato de archivos tocados, Compose config y diff-check aprobados. Build no concluido: Next 16.4.2 detuvo un intento por vulnerabilidad conocida y el siguiente se interrumpió antes de terminar. Validación visual responsive pendiente.
- Ninguna historia está integrada en Git: los cambios siguen sin commit en el checkout `main`.

## MAINT-01 y documentación
- No se encontró artefacto MAINT-01 en los documentos o skills del checkout. La auditoría local inicial de ramas/status sí se realizó; no se hicieron cambios de mantenimiento.
- Los tres agentes intentados no pudieron iniciar trabajo por límite de uso; no se delegará en este bootstrap.
- `docs/OPERATIONS_RUNBOOK.md` indica última verificación 2026-10-17 y describe worker/PostgreSQL/Redis; el contexto vigente declara runtime stateless D-042. Tratar el runbook como obsoleto hasta reconciliarlo.
- `docs/PROJECT_CONTEXT.md` es la referencia de continuidad vigente; sus secciones inferiores indican que son históricas cuando contradicen el estado superior.

## Bloqueos conocidos
- Next.js 16.4.2 reporta una vulnerabilidad conocida; actualización pendiente en una tarea autorizada.
- No hay Chromium disponible en este entorno para revisar los cambios UX en 320 px, tablet y escritorio.
- No se confirmó estado remoto actual de PRs en este bootstrap; los refs locales no bastan para asegurar que sigan abiertos.

## Próximas tres acciones
1. Revisar visualmente UX-MATCH-01 y UX-PLAYER-01 con Chromium y cerrar sus pendientes de aceptación.
2. Resolver el aviso de seguridad de Next en una tarea separada y volver a ejecutar el build frontend afectado.
3. Reconciliar el runbook operativo con D-042 y verificar en GitHub el estado de PRs antes de cualquier integración.

No se ejecutaron tests, builds, instalaciones, auditorías extensas, commit, merge, push ni despliegue en BOOTSTRAP-01.

## INTEGRATION-02 — 2026-11-30

- Worktree `/tmp/improved-train-integration-02`, rama `integration/integration-02-ux`, base #108 `8a4ff63fdaa7bc7be4fe06f94e33ec0b38de9093`. Cambios sin commit.
- Checkout original preservado; respaldo verificado SHA-256 en `/tmp/improved-train-integration02-backup-20261130003830`. El respaldo contiene archivos modificados/no rastreados, parches de índice y árbol, y estado. `/tmp` puede ser temporal.
- Se conservan estados de relaciones e i18n de #108; el enlace del participante abarca campeón y nombre, con alternativa estática para identidad incompleta. Dashboard incorpora alineación y compactación responsive.
- 44 pruebas focalizadas aprobadas, incluyendo cobertura parcial, identidad ambigua y ES/EN/PT-BR; lint de archivos afectados y type-check aprobados. Revisión visual pendiente: no se detectó navegador compatible.
- Build frontend completado correctamente con Next 16.4.2; no se desactivaron controles. El aviso de seguridad previo sigue pendiente de evaluación en su tarea autorizada. Sin push, merge, PR ni despliegue.

## INTEGRATION-03 — revisión técnica y preservación

- Se comparó el diff con #108 `8a4ff63`. La navegación conjunta, el nombre y los ajustes responsive están presentes. La lógica de relaciones y sus estados de cobertura e identidad permanecen; usa etiquetas y conteos inline de #108 en lugar de las insignias separadas Aliado/Rival/P1 del trabajo local original. El indicador del jugador consultado es texto, no la insignia compacta original: aceptación visual y de producto pendiente. La clase `competitive-performance-section` no tiene reglas CSS propias; la separación procede de `.competitive-performance`.
- La copia mantiene las claves traducidas de #108 y las 44 pruebas previas, lint, tipos y build documentados; no se repitieron. Las pruebas no sustituyen una inspección visual en ES/EN/PT-BR ni validan por sí mismas cada detalle de UX original.
- No se detectó Chromium, Chrome o Firefox en PATH ni en caché de Playwright inspeccionada. Revisión visual 390/768/1440 pendiente.
- Next.js 16.4.2 está dentro del rango afectado de [GHSA-7qx7-33qx-rqx2](https://github.com/vercel/next.js/security/advisories/GHSA-7qx7-33qx-rqx2) y [GHSA-f3mh-rxg3-f5g2](https://github.com/vercel/next.js/security/advisories/GHSA-f3mh-rxg3-f5g2), entre otros; 16.4.5 contiene las correcciones según [release oficial](https://github.com/vercel/next.js/releases/tag/v16.4.5). La aplicabilidad a esta instalación requiere evaluar las precondiciones. No se conservó el identificador exacto del aviso genérico anterior, así que no se le atribuye un GHSA concreto. Actualización de dependencias pendiente por separado.
- Respaldo privado verificado en `/home/dokker/.local/state/improved-train-backups/`; el respaldo generado después de esta anotación incluye este checkpoint. No se modificó el checkout original ni se creó commit.

## RELEASE-07-RC — preparación detenida

- Worktree persistente `/home/dokker/.local/state/improved-train-release-07-rc`, rama `release/release-07-rc`, base #108 `8a4ff63`; cambios sin commit. Conserva INTEGRATION-02 y UX-LIVE-01 sin incluir UX-LIVE-02. Respaldos verificados: `/home/dokker/.local/state/improved-train-backups/release07-inputs-20261130-005333`.
- Next y eslint-config-next actualizados de 16.4.2 a 16.4.5; `npm audit --omit=dev`: cero vulnerabilidades. 98 pruebas frontend, lint y type-check aprobados; `docker compose config --quiet` aprobado. Build web llegó a compilar y completar TypeScript, pero fue cancelado al caer el disco a 342 MB; no se declara aprobado. Imagen Docker local cancelada por el mismo motivo. No hay imagen RC.
- Restore .NET 10 en contenedor terminó con código 0; sus paquetes estaban en almacenamiento temporal del contenedor. Build/test/format .NET y build completo de Compose pendientes. Host con SDK .NET 8, imagen SDK 10.0.402 presente. No se dispone de navegador detectado; revisión 390/768/1440 pendiente. Relaciones inline de #108 requieren aceptación visual.
- Runtime inspeccionado solo en lectura: API y web sanas, web en 8081. Rollback histórico `project-echo-release06-web:6b45220` existe (ID sha256:c5a601b112bf3eff80800a947473bb391b5971d9856f2d6e68baaa10b78899eb); debe validarse su pertinencia antes de usarla. No se desplegó, publicó ni hizo commit.
- Bloqueo prioritario: liberar espacio mediante una acción autorizada por el usuario y repetir build, controles .NET, contenedores y revisión visual antes de presentar la candidata como lista. Un preview aislado requiere API simulada y puerto separado, sin usar credenciales ni el stack productivo.

## RELEASE-07-RC-02 — validación en almacenamiento externo

- Se copió el código sin secretos ni dependencias a `/mnt/media/improved-train-rc02/source`; los 17 archivos modificados o nuevos coincidían por SHA-256 antes de validar. npm, NuGet, temporales, `.next` y salidas .NET se ubicaron en `/mnt/media/improved-train-rc02` sin borrar datos.
- Build frontend Next 16.4.5 aprobado. Artefacto standalone ARM64 `/mnt/media/improved-train-rc02/release07-web-standalone-arm64.tar.gz`, gzip verificado; SHA-256 `905a3ed7190241d748ac3158df50d1f2357be34656ba8e1478b8236a19d1ab92`. No es una imagen Docker.
- Restore y build .NET 10 aprobados, cero errores; integración 35 aprobadas y una omitida; unitarias 130 aprobadas, dos omitidas y una fallida (`AppHeadersAreLearnedAcrossPlatformClientClones`, esperaba 1 y obtuvo 2). La prueba fallida pasó al repetirse sola. `dotnet format --verify-no-changes` aprobado; la suite completa mantiene resultado fallido.
- Compose config aprobado. Docker Root Dir sigue en `/var/lib/docker`; con 765 MB libres en raíz, imagen ARM64 y build completo de contenedores siguen pendientes para no afectar servicios. API y web existentes saludables. No se modificó Docker daemon, ni se eliminaron imágenes o volúmenes.
- Preview ficticio definido en `/mnt/media/improved-train-rc02/preview/README.md`, con API, gateway de imágenes DEMO, red interna y puerto 127.0.0.1:38081. Compose config, sintaxis y respuestas de fixtures validadas sin levantar servicios. Imagen y health checks de preview pendientes; no se desplegó.

## Perfil — jugadores con los que has coincidido

- Tarjetas responsive con nombre y total, contadores de aliados/rivales mediante iconos y tooltips accesibles en ES/EN/PT-BR; conservan enlaces de partidas. Se advierte cuando alguna coincidencia no tiene equipo identificable; no cambia la lógica de relaciones.
- Validación en copia aislada de `/mnt/media/improved-train-rc02/source`: 100 pruebas frontend, lint, type-check y build aprobados. `git diff --check` aprobado. Pendiente revisión visual y asistiva real; la preview real continúa con la compilación anterior, sin reinicios ni despliegue.

## PREVIEW-UPDATE-01

- Preview real actualizada en 127.0.0.1:38081 al build `Te1ky6u2_RAwk8d7oCEGn` de tarjetas de jugadores coincidentes; backend aislado en 127.0.0.1:38082 sin reinicio. La comparación de 90 archivos frontend entre worktree y fuente compilada no encontró diferencias; la compilación y 100 pruebas frontend habían aprobado.
- Backup verificado del runtime y configuración previos en `/mnt/media/improved-train-rc02/preview/backups/preview-update-01`, build anterior `jx6jBEdNu1rqZZsLglW4b`. Script de rollback `/mnt/media/improved-train-rc02/preview/rollback-ux-cleanup-01.sh`.
- Health frontend/backend, rutas principales, catálogo e imagen reales, consulta Riot, historial de cinco partidas y detalle pasaron. El título nuevo figura en HTML servido; revisión visual y asistiva en navegador pendientes. Producción sigue saludable sin modificación. No hubo push ni merge.

## UX-CLEANUP-02 y UX-HEADER-01

- Las tarjetas de jugadores coincidentes usan una fila compacta con contadores, total y desplegable; en móvil el desplegable pasa a una segunda línea y se preservan avisos y enlaces. Rango centrado respecto al selector y fecha de inicio retirada de la tarjeta de partida sin alterar el tiempo transcurrido.
- Validación focalizada de tarjetas, relaciones, rango y dashboard aprobada; lint de archivos afectados, type-check y `git diff --check` aprobados. Se corrigió una expectativa de prueba sobre el formato localizado del tiempo y se repitió el archivo afectado. No se ejecutó revisión visual; la preview sigue en la versión previa.
