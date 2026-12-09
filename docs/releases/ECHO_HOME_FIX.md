# ECHO-HOME-FIX — Encabezado y partida activa

Fecha: 2026-12-09. Rama: `fix/echo-home-header-active-game`.
Base: `origin/main` 3267ba54b83be617be2e60b35dd41b6cb3b1da84.
Worktree aislado: `/tmp/improved-train-echo-home-fix`.

## Causas y correcciones

El encabezado imponía máximo y mínimo de 116 px, aunque el selector, emblema,
rango y LP necesitaban más altura. Los grupos estrechos también comprimían
la fecha contra el botón. Se elimina el máximo, se usa altura intrínseca,
flex wrap en actualización y dos filas del header por debajo de 1440 px.
Avatar, rango, selector y sesión siguen usando los componentes Echo.
La inspección DOM encontró además un margen izquierdo heredado de 160 px
combinado con un ancho que descontaba una sidebar de 86 px. Se alinea el
margen con la sidebar actual (86/64/0 px). No se oculta contenido para encajar.

Spectator-V5 recibe **encryptedPUUID**, aunque la ruta conserve el segmento
`by-summoner`. El cliente usaba preferentemente Summoner ID, o devolvía null
si fallaba con 404 la consulta previa Summoner-V4 del owner. Ahora consulta
Spectator directamente con el PUUID recibido y la plataforma seleccionada.
No se cambia la lógica de participantes ni se intenta resolver identidades ocultas.

Contrato verificado en el recurso oficial público
[API details Spectator-V5](https://developer.riotgames.com/api-details/spectator-v5)
y [operación getCurrentGameInfoByPuuid](https://developer.riotgames.com/apis#spectator-v5/GET_getCurrentGameInfoByPuuid).
SHA256 del recurso consultado:
`d126da7dc2fd848d37d626bac5be35433ff39f7b536df318cea61452d55e7661`.
[Riot routing](https://developer.riotgames.com/docs/lol#routing-values_platform-routing-values):
LAN utiliza `LA1` / `la1.api.riotgames.com`; `LAN1` no es el identificador del routing.

## Estados y límites

- 200 Spectator: partida activa y acceso al detalle.
- 404 Spectator: resultado vacío/null, sin partida encontrada.
- 401/403 Riot: excepción conservada en cliente; solo active-game responde 403
  seguro para mostrar «Información no disponible o restringida». No implica
  que se pueda determinar si la causa es credencial o privacidad.
- 429: limiter y Retry-After compartidos; agotamiento se propaga como 503.
- 5xx/transporte/timeout: error de verificación; nunca ausencia. Presupuesto
  agotado: 504. Cancelación del consumidor llega a la consulta upstream.
- Sin caché de active-game: cada comprobación explícita consulta de nuevo.
- Reintento manual disponible tanto sin partida como con error; una referencia
  de solicitud impide concurrencia. Sin polling ni reintento automático frontend.
- Textos disponibles en ES/EN/PT-BR. Se conserva Button y su foco visible.

## Consulta real: bloqueo documentado

El PO confirmó que la cuenta solicitada estaba en partida al intentar la
comprobación. La credencial común de runtime devolvió **HTTP 403** en la etapa
**Account-V1**, routing efectivo **americas**. No se obtuvieron identidad ni
plataforma; no se llegó a Spectator y no se puede confirmar la plataforma de
la cuenta ni atribuirle un resultado activo/inactivo. No se guardaron claves,
PUUID, Summoner ID ni payloads reales. No se alteraron credenciales.

Pendiente: repetir con una credencial operativa y cuenta en partida para
validar el resultado real. Las pruebas simuladas demuestran routing LA1 y el
contrato PUUID, pero no sustituyen esa comprobación.

## Validación técnica y visual

- Frontend: 115/115 pruebas; lint, type-check y build aprobados.
- .NET completo: restore, build Release sin warnings/errores, 148 unitarias y
  50 integración aprobadas; tres benchmarks opt-in omitidos. Formato aprobado.
- 31 casos backend nuevos cubren identidad, routing, estados HTTP, errores,
  cancelación, Retry-After y conservación de participantes sin identidad.
- Compose config y build API/web aprobados; preview aislado en puerto 8083.
- Capturas y métricas: [evidencia visual](echo-home-fix-captures/README.md).
  Fixtures sintéticos de Gran Maestro/1391 LP, nombres largos y estados de sesión.
  Las pruebas y capturas automatizadas no llaman a Riot.
- `git diff --check` aprobado.

## Preview e integración

Proyecto Compose independiente `echo-home-fix-preview`, red propia, web en
`http://192.168.100.50:8083`; API accesible solo internamente en 8080/tcp.
La credencial se hereda en memoria del runtime existente sin imprimirla ni
crear archivos de secretos. Web/API con health checks. No modifica servicios,
volúmenes, puertos ni imágenes de 8080/8081/8082.

No incluye el commit del PR #150, el rediseño de partida del PR #151 ni el
parche local del header de historial del Home. Esos trabajos se conservan
en sus ramas/worktrees/stash. Publicación como Draft, sin merge.
Para retirar exclusivamente el preview: `docker compose -p echo-home-fix-preview stop`.
No requiere migraciones ni modificación de datos; una futura integración se
revierte mediante PR, sin operaciones destructivas.
