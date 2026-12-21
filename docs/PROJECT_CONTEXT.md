## ECHO-CHAMPION-INTELLIGENCE-02 — PR 3

Rama `feature/echo-champion-intelligence-02-pr3` apilada sobre #168.
Posiciones de equipo completo y elixires en Champion Insights. Se reutiliza
el replay del ledger y el preview 18089 usa PostgreSQL de solo lectura.
[Reglas, contrato y cobertura](features/ECHO_CHAMPION_INTELLIGENCE_02_PR3.md).

## ECHO-CHAMPION-INTELLIGENCE-02 — PR 2

Rama `feature/echo-champion-intelligence-02-pr2` desde el HEAD de #167.
Core Build cronológico y orden de compra a partir del ledger local.
Preview independiente en `http://127.0.0.1:18087` con PostgreSQL de solo lectura.
[Metodología, consulta y cobertura](features/ECHO_CHAMPION_INTELLIGENCE_02_PR2.md).

## ECHO-CHAMPION-INTELLIGENCE-02 — PR 1 — 2026-12-20

La rama `feature/echo-champion-intelligence-02-pr1` parte de `e040a78`,
cabecera acumulada del PR #166. Champion Insights amplía el contrato actual
con Pick Rate, Role Rate, KDA medio individual, duración mediana y las tres
combinaciones de hechizos más observadas. Pick Rate usa partidas elegibles del
mismo parche/región/cola y cuenta cada partida una vez aunque el campeón figure
más de una vez. Role Rate usa apariciones del campeón en roles válidos. KDA es
el promedio de `(kills + assists) / max(deaths, 1)` por participante; la
duración es la mediana continua de duraciones por partida, redondeada al segundo.
Los pares de hechizos se ordenan por ID antes de agrupar y sus porcentajes usan
solo observaciones válidas.

La UI conserva retrato, habilidades, filtros e información actual. La cabecera
usa ocho KPI en cuatro columnas; Hechizos de invocador y Orden de habilidades
comparten una fila 30/70 en escritorio y se apilan hasta 768px. Data Dragon
provee iconos y tooltips con descripción/enfriamiento. No se expone Ban Rate.

La validación SQL se ejecutó solo en lectura: PostgreSQL del corpus, campeón
804, BOTTOM, 16.24, cola 420, `la1`, cinco mediciones intercaladas con
`EXPLAIN (ANALYZE, BUFFERS)`. Mediana de ejecución: 147.4 ms en `e040a78` y
150.7 ms con PR 1 (+2.2%); buffers leídos 0 en ambas y mediana de buffers en
caché 7,652 frente a 7,769. La base compartida no se modificó.

Preview privado local en `http://127.0.0.1:18085`, con API aislada en el
puerto 18084 y sesiones PostgreSQL `default_transaction_read_only=on`; no
ejecuta migraciones, captura ni llamadas a Riot. Matriz Chromium aprobada en
ocho resoluciones × ES/EN/PT-BR: sin overflow, ocho KPI, seis iconos de hechizo
y 72 celdas de habilidades. Unit tests .NET: 280 aprobadas, 2 omitidas;
integración PostgreSQL aislada: 4 aprobadas; frontend: 188 aprobadas. Draft PR
https://github.com/D0kker/improved-train/pull/167, apilado sobre
`feature/echo-champion-skill-order-01`, commit `3eb3f6b`. En esta revisión
GitHub todavía no reportaba checks ni una ejecución CI para la rama; el preview
sigue privado en worker-1.

## ECHO-CHAMPION-SKILL-ORDER-01 — 2026-12-18

Rama independiente `feature/echo-champion-skill-order-01` desde `ad41ec1`
(#165), que conserva #164. Se retira el pie de las tres tarjetas de runas y
se añade Orden de habilidades entre Runas y Equipment, con matriz 4×18,
catálogo oficial y tooltips, prioridad/Win Rate/Pick Rate localizados.
API aditiva `skillOrder`, consulta PostgreSQL parametrizada compartida y caché
existente. Selección por secuencia completa repetida o prefijo real más largo;
denominadores condicionados al horizonte, sin inventar habilidades ni niveles.
Perfiles verificados Lux/Veigar/Yunara, parche 16.24; otros perfiles/parches
muestran datos insuficientes. Fuente, auditoría, contrato y limitaciones en
[el informe](features/ECHO_CHAMPION_SKILL_ORDER_01/README.md).

Preview privado worker-1:
<http://192.168.100.50:18145/champions/99?role=UTILITY&patch=16.24&queueId=420>.
API loopback 18146 y PostgreSQL existente en sesiones de solo lectura, pool 8.
El modo optativo ReadOnly impide migraciones, retención y captura del preview;
no dispone de clave Riot. Sin cambios en crawler, checkpoints o cola durable.
8080 conserva `ad41ec1`, publicado por el PO en la sesión anterior; demás
ambientes intactos. Sin merge ni nuevo despliegue sobre 8080.

Restore/build/formato .NET, 277 unitarias y 153 integraciones pasan; frontend
lint/tipos/build y 170 pruebas pasan. Chromium aprobó 48 combinaciones de contexto,
idioma y ancho; API y SQL independiente coinciden en cuatro contextos reales.
Prettier de archivos editados y diff-check pasan; format-check global conserva
nueve avisos preexistentes. CI remota: consultar el SHA final del Draft PR.

## Equipment compacto — 2026-12-17

Rama `feature/echo-equipment-compact` desde `8c9188e`, conservando la mejora
reciente del encabezado de runas. Se retiran descripciones de Equipment,
contadores de cobertura y nota de Core Build de las tres traducciones.
Títulos con 12 px de separación; Botas/Trinkets alineados y de igual altura
en escritorio. Permanecen cantidades, iconos de 48 px, porcentajes y etiquetas,
así como estados de carga/error/sin datos. Contratos y cálculos sin cambios.
Preview standalone privado de worker-1 en
<http://192.168.100.50:18143/champions/99?role=UTILITY&patch=16.24&queueId=420>,
enlazado solo a la IP LAN; consulta estadísticas existentes a través de 8080.
No se modifican 8080, otros previews, API, PostgreSQL ni crawler/checkpoints.
Lint, tipos, 164 pruebas, build, Prettier de archivos editados y diff-check
aprobados. Format-check global conserva nueve avisos preexistentes.
Chromium valida ocho viewports en ES/EN/PT-BR y capturas antes/después.
[Informe](features/ECHO_EQUIPMENT_COMPACT/README.md). Publicación HTTPS según
la autorización del PO en esta sesión; no se hace merge ni despliegue en 8080.

## Cabecera compacta de runas — 2026-12-17

En `feature/echo-champion-abilities-runes` (Draft PR #164), Win Rate y
puntaje estadístico pasan a la cabecera de las tres configuraciones de runas.
El pie conserva partidas, victorias y derrotas. Container queries adaptan las
métricas al ancho de cada tarjeta. Cálculos, Equipment y Matchups no cambian.
[Validación y capturas](features/ECHO_RUNE_HEADER/README.md).
Preview frontend independiente en
<http://192.168.100.50:18142/champions/99?role=UTILITY&patch=16.24&queueId=420>,
con lecturas a través de 8080. 8080 conserva `aa03447`; API, PostgreSQL,
crawler, intervalos y checkpoints no se modifican.
Lint, tipos, 161 pruebas, build y diff-check pasan. Format-check global reporta
nueve archivos preexistentes; los archivos editados cumplen Prettier.
Publicación HTTPS autorizada explícitamente por el PO ante ausencia de claves
SSH. Sin merge ni despliegue sobre ambientes compartidos.

## ECHO-CHAMPION-INSIGHTS-01 — rama aislada (2026-12-10)

Rama feature/echo-champion-insights-01 desde Tier List 5fc667c; origin/main
verificado 396aa6a. Worktree /data/projects/improved-train-echo-champion-insights-01.
Enlace accesible por campeón–rol, ficha histórica con resumen compartido,
3 runas, 5 objetos y hasta 5 enfrentamientos desfavorables por Wilson superior.
SQL parametrizado con contexto y calidad comunes a Tier List; se excluyen
incompletos/QA también de la lista para mantener correspondencia. Sin DDL.
Pool compartido, caché 64 entradas, intervalos Wilson existentes, ES/EN/PT-BR.
Preview privado de lectura en 18115/18116; no modifica 8080–8083 ni #159.
Contrato, SQL, evidencia y límites: [informe](features/ECHO_CHAMPION_INSIGHTS_01/README.md).
Validación: 247 unitarias .NET, 133 integraciones, 147 frontend; SQL de lectura,
lint, tipos, builds, formato y seis resoluciones Chromium aprobados. Coincidencia
real con Tier List verificada; mint/dorado y retorno de filtros sin overflow.
PR Draft apilado [#160](https://github.com/D0kker/improved-train/pull/160)
contra feature/echo-tier-list-01; checks remotos en curso. No merge ni
despliegue compartido.

## Tier List — etiquetas de cola y puntaje visual (2026-12-10)

Mejora UX sobre PR #159: se reutiliza queueLabel para selector y contexto,
con IDs numéricos conservados. Nombres ES/EN/PT-BR y fallback Cola/Queue/Fila ID.
El valor Wilson se presenta como Puntaje de tier / Tier score / Pontuação de tier,
con descripción accesible y la misma tipografía del Win Rate; solo cambia su
color a --echo-gold. Sin cambios en API, SQL, estadísticas ni dependencias.
Validación frontend, lint, tipos y build; Chromium en seis resoluciones confirma
20 px y peso equivalente para ambas métricas, dorado rgb(232,197,106), sin
overflow/solapamientos y controles de 44 px. Evidencia en el informe de la función.
Preview aislado LAN en 18095; 8080–8083 no se modifican. Esta mejora visual aún
no se ha desplegado en 8082: allí sigue la revisión 5db681f registrada debajo.

## ECHO-TIER-LIST-02 — publicado en 8082 (2026-12-10)

Por autorización explícita posterior del PO se publicaron API y web de
`5db681fa495f59ef531f36609441cd3165ce6632`, imágenes
`echo-tier-list-api:5db681f` y `echo-tier-list-web:5db681f` (linux/amd64).
URL: `http://192.168.100.50:8082/tier-list`.
Contenedores `echo-task113-sandbox-api-1` y
`echo-match-ux-04-sandbox-web-1` saludables. Se conservaron los proyectos,
secretos runtime, flags de ingesta, volúmenes y redes existentes.
ApplyMigrationsOnStartup=false: no se ejecutan migraciones al arrancar;
versiones de esquema 1–5 verificadas sin cambios. La web se compiló con
API_BASE_URL=http://build-intel-api:8080 para los rewrites correctos.

Chromium en 8082: seis resoluciones, sin overflow/solapamientos y controles de 44 px.
Página y API Tier List HTTP 200; contrato real verifica Wilson, posiciones
separadas y ausencia de campos retirados. El despliegue comparó IDs, imágenes y
StartedAt de todos los otros contenedores: idénticos antes/después. 8080, 8081
y 8083 siguen HTTP 200. No hubo merge a main. Configuraciones Compose y
rollback sin secretos: `/home/dokker/.local/state/echo-tier-list-8082/`.
Las imágenes anteriores permanecen disponibles. El despliegue no amplía
la autorización de ingesta ni ejecuta búsquedas de jugadores de prueba.


## ECHO-TIER-LIST-01 — acceso privado LAN corregido (2026-12-10)

El preview también escucha explícitamente en `192.168.100.50:18095` para
revisión desde el equipo del PO: `http://192.168.100.50:18095/tier-list`.
La instancia loopback 18095 sigue disponible; ambas usan API exclusivamente
en `127.0.0.1:18096`. Página y proxy API verificados con HTTP 200 por LAN.
No hay bind comodín, exposición pública ni cambios en 8080–8083.

## ECHO-TIER-LIST-02 — clasificación Wilson (2026-12-10)

Actualización sobre el mismo PR Draft #159 y rama feature/echo-tier-list-01,
partiendo de HEAD verificado 43d738b; origin/main verificado en 396aa6a.
Wilson inferior 95 % sin redondear determina tiers y orden. ALL conserva cada
combinación campeón–rol; el Win Rate informa. No hay mínimo de partidas ni
estados de elegibilidad. API, tipos, SQL, frontend, traducciones y pruebas
actualizados; contexto por parche/cola/región, ceros y caché se preservan.
Validación local: 242 unitarias .NET, 111 integraciones y 138 frontend;
SQL READ ONLY, lint, tipos, builds y formato pasan. Chromium verifica seis
resoluciones sin overflow/solapamientos y controles de 44 px.
Sin escrituras o DDL en PostgreSQL ni cambios en 8080–8083.
[Contrato, SQL, límites y capturas](features/ECHO_TIER_LIST_01/README.md).

## Build Intelligence — captura automática del detalle (2026-12-09)

Rama local `feature/build-intel-auto-capture`, desde `origin/main` actualizado
`83a3e0f`, en `/data/projects/improved-train-auto-capture`. Detalle GET/POST
encola solo la partida seleccionada; búsqueda/recientes no capturan. Spool
normalizado durable privado y BackgroundService reutilizan F5A, con recuperación,
cola acotada, cupo UTC100, supresión y borrado por PUUID. Campos extendidos y
controles: [informe](BUILD_INTELLIGENCE_AUTO_CAPTURE.md), decisión D-052.
Release y pruebas focalizadas aprobadas: 65 unitarias, 46 integraciones,
controles Local y end-to-end Development. Respuesta sintética 582,7 ms frente
al baseline síncrono de 14,36 s; persistencia de 44,47 s fuera de la respuesta. Diez
participantes y 122 filas verificadas; limpieza de 136 claves propias confirmada.
Coste orientativo piloto de 100/día: USD 1,38–1,43/mes, con límites en el informe. Sin cambios frontend,
8080–8083, despliegue, IAM o infraestructura AWS. Defaults reales apagados;
#114 y autorización PO siguen pendientes. Commit exclusivamente local; no push.

Validación PO en 8082 (2026-12-09): desplegados localmente API y web de
`7ce86bee939ca7196564bb536daee753c817af3a` en los contenedores
`echo-task113-sandbox-api-1` y `echo-match-ux-04-sandbox-web-1`. La API está
conectada al web mediante el alias `build-intel-api`; su readiness confirma STS
DataTester y `DescribeTable` en Development. Cola en el volumen exclusivo
`echo-task113-build-intel-queue`; credenciales en tmpfs, montadas solo lectura.
Prueba sintética del endpoint: 10 participantes, 100 eventos, 122 filas de
partida y deduplicación desde diez identidades; limpieza verificada por lectura
consistente. Reinicio controlado conservó el volumen. Ingesta real desactivada
(`SyntheticDataOnly=true`, `RealDataAuthorized=false`); #114 continúa pendiente.
URL manual: `http://192.168.100.50:8082`. Manifiestos y rollback sin secretos en
`/home/dokker/.local/state/project-echo-main-refresh/8082-build-intel-*.json`;
renovación temporal con `renew-8082-datatester.sh` en el mismo directorio.

Revisión de activación privada (2026-12-10): el puerto publicado de web está
limitado a `127.0.0.1:8082` y `192.168.100.50:8082` (sin bind comodín); la
primera dirección sirve Tailscale Serve en `:8443`, solamente en el tailnet, y
Funnel también informa `tailnet only`. La URL directa del servidor en la LAN es
`http://192.168.100.50:8082`. El Developer API Policy enumera
como casos de clave personal mostrar estadísticas propias y herramientas de
entrenamiento con historial propio; la política general exige que todos los
productos se registren/auditen y que los cambios de funcionalidad también se
auditen. #114 sigue abierto, sin comentarios ni evidencia del estado de registro
o auditoría de Build Intelligence. No se consultó Riot ni se activó ingesta real;
flags conservan `SyntheticDataOnly=true` y `RealDataAuthorized=false` hasta
confirmar en Developer Portal la aplicación auditada, el cambio de captura y la
asociación/vigencia de la clave actual.

## BUILD-INTEL — integración de código a main (2026-12-09)

La rama `feature/build-intel-dynamodb` incorporó el `origin/main` que contiene
Echo UI. La resolución conserva inventarios parciales para la captura histórica
y entrega a Echo solo inventarios completos de siete posiciones. Build
Intelligence permanece deshabilitada por defecto: API histórica, persistencia
real y runtime; no se activa backfill. Las pruebas locales de Release, suites
.NET, DynamoDB Local, web y Compose aprobaron. La integración a main depende
del PR y de sus checks obligatorios. #114 sigue bloqueando datos Riot reales;
F5B e IAM Roles Anywhere/PKI continúan pendientes según #155.

## RELEASE-09 — consolidación de Match UX (2026-12-09)

El PO aprobó UX-02, UX-03 y UX-04 como base visual del frontend Echo, con mejoras menores pendientes; las siguientes historias se enfocan en funcionalidades. UX-02 se integró mediante PR #154 en `9abcc206e1c8c61aa26a4a051a6deb96037b949b`. PR #156 continúa la integración de UX-03/04 hacia main, con CI web, .NET y containers obligatorio antes del merge. El merge commit de #156 será la nueva línea base de RELEASE-09; consultar `origin/main` actualizado para su SHA final.

El árbol de aplicación de `3bf9709` coincide con la revisión desplegada `75cd505`; los cambios posteriores solo documentan evidencia. El HTTP 403 de Riot Account-V1 continúa sin resolver y la validación de datos reales sigue limitada. No se autorizó despliegue para esta release: 8080–8083, imágenes, contenedores y rollback se conservan. Las nuevas historias deben partir del último origin/main con ramas y worktrees independientes.

Auditoría npm de producción: cero vulnerabilidades. Dependabot está deshabilitado en el repositorio; restore/validación .NET se comprueba en Actions. No se incorporan AWS, DynamoDB, cambios de dependencias ni funcionalidades ajenas.

## ECHO-MATCH-UX-04 — compactación estructural (2026-12-09)

Rama `feature/echo-match-ux-04` creada desde UX-03 `275d4b0a3d22b26ce113cda10d07b9b9929fbe47`, cuyo ancestry conserva UX-02 `612f321` y `origin/main` `196cd707`. Se midió primero el dashboard Home y Match: la fila independiente de retorno más el gap del contenedor desplazaban el resumen 33–58 px; el selector `.analysis-team li` también aplicaba grid, padding y bordes a los slots internos de `MatchInventory`. El retorno ahora comparte encabezado con título/cobertura y el layout de filas usa áreas Grid identidad/inventario/KDA con selectors limitados al roster. No cambia contrato, lógica de inventario, API ni llamadas Riot.

Frontend 134/134, lint, type-check, build y Prettier dirigido pasan. Chromium con fixture validó 1672/1440/1366/1024/768/390: título a +5 px del Home desktop/tablet y −8 px móvil; filas desktop 181→137 px; grupos en línea a 8 px y objetivos 44×44; sin overflow. En tablet/móvil inventario queda en la segunda línea; la altura mantiene disclosures históricos, nombres largos y el slot envuelto si hay ocho objetos. Capturas y matriz: [ECHO-MATCH-UX-04](design/ECHO_MATCH_UX_04/README.md).

El sandbox 8082 sirve UX-04 desde la imagen `echo-match-ux-04-web:75cd505`, con revisión `75cd5058b46df063d6f38d03d855935257c94958`; web y API están saludables y responden HTTP 200. Chromium confirmó la composición desplegada a las seis resoluciones, con diez inventarios, sin overflow y targets de 44×44 px. UX-03 permanece detenido y preservado con imagen de rollback; instrucciones: `/tmp/ECHO_MATCH_UX_04_8082_ROLLBACK.md`. No se modificaron 8080/8081/8083 ni main.

## ECHO-MATCH-UX-03 — compactación visual (2026-12-09)

Rama/worktree aislados `feature/echo-match-ux-03`, desde el head remoto de
ECHO-MATCH-UX-02 `612f321ae37b8f16308755d9668998745953f3d4`. El resumen inicia
36 px antes en desktop y 12 px antes en móvil. Filas estándar bajan de 204 a
177 px en desktop y de 199 a 177 px en móvil; el inventario queda a 4 px de la
identidad, conservando targets de 44 px, catálogo, slots y disclosures.
Frontend 134/134, lint, type-check, build, Prettier dirigido (CSS y captura README)
y diff-check aprobados.
Chromium validó 1672/1440/1366/1024/768/390 sin overflow ni solapamientos.
Capturas y matriz: [ECHO-MATCH-UX-03](design/ECHO_MATCH_UX_03/README.md).
Revisión con preview temporal en 127.0.0.1:18085, ya detenido; el sandbox
8082 conserva ECHO-MATCH-UX-02, sin cambios a 8080/8081/8083.

## ECHO-MATCH-UX-02 — detalle de partida unificado (2026-12-09)

Implementación aislada `feature/echo-match-ux-02` desde `origin/main`
`196cd7075472d7f85ac364336144bc936cad77dd`. El detalle usa superficies y
patrones Echo, dos paneles de equipo responsive y diez inventarios finales
reutilizando el catálogo por locale y `MatchInventory`; relaciones históricas
secundarias quedan en disclosures accesibles. El contrato de participante
expone `itemIds` y `roleBoundItemId` opcionales desde Match-V5 sin nuevas
llamadas Riot. Capturas de fixture sintético y matriz Chromium 1672/1440/1366/
1024/768/390 en [ECHO-MATCH-UX-02](design/ECHO_MATCH_UX_02/README.md).
Validación local: frontend 134 tests, lint, type-check, build; .NET 153
unitarias (2 omitidas), 51 integración (1 omitida), build API y diff-check.
PR #154 Draft abierto; commit `612f321` desplegado en el sandbox 8082 para
revisión. El contenedor/API anterior permanece preservado para rollback.

# Contexto vivo del proyecto

## ECHO-CHAMPION-ABILITIES-RUNES-01 — 2026-12-11

Rama `feature/echo-champion-abilities-runes` desde `deploy/echo-8082` (`9110594`).
Habilidades y runas localizadas se resuelven por parche en Data Dragon y los
fragmentos provienen del catálogo separado de cliente. Preview LAN de solo
lectura en `192.168.100.50:18141`. Catálogos, fallbacks y validación en el
[informe de la historia](features/ECHO_CHAMPION_ABILITIES_RUNES_01/README.md).


## F5B — activación real preparada, aún NO-GO (2026-12-09)

Se contrastó la matriz de #114 con General Policies, League, Portal y API
Terms vigentes; [matriz, latencia, piloto y costos](BUILD_INTELLIGENCE_F5A_COMPLIANCE.md)
y [solicitud en inglés para Riot](BUILD_INTELLIGENCE_RIOT_APPLICATION.md).
La captura ahora excluye custom y modos no revisados con una guarda de colas
Summoner's Rift 5v5 probada con mocks. No hay evidencia del estado de registro
ni respuesta de Riot para almacenar diez participantes/timeline y relaciones.
Antes de datos reales faltan cupo diario durable de 100 Match ID nuevos,
borrado verificable por PUUID, métricas F5A runtime, retención aprobada, clave
adecuada y autorización PO. La primera consulta sintética F5A tardó 14,36 s;
el pacing de 111 escrituras a 125 ms domina el tiempo. El piloto propuesto es
privado, sin backfill ni API Build Intelligence pública, con meta USD 5/mes.
Todas las flags reales siguen apagadas. F4C permanece aplazada en #155.

## F5A — captura integral sintética validada en Development (2026-12-09)

SSO DataTester verificado por STS; backend temporal en Development respondió
`/health/ready` en loopback con caché SSO oculta. El flujo productivo de captura
con Riot simulado y DynamoDB Development real persistió una partida de diez
participantes y 100 eventos, recuperó un timeline parcial, evitó consultas
redundantes al mock Riot desde los diez jugadores y limpió 124 claves por
manifiesto con lecturas consistentes y convergencia del GSI. Para la fixture
comparable: 121 WRU de tabla, 20 WRU de GSI y 70.613 bytes estimados de
almacenamiento; diez consultas repetidas consumieron 65,5 RRU. Release,
DynamoDB Local y AWS sintético aprobaron. Evidencia y comandos:
[resultados F5A](BUILD_INTELLIGENCE_F5A_RESULTS.md). GO técnico de F5A
sintética; #114 sigue bloqueando datos Riot reales, backfill y API pública.
IAM Roles Anywhere/PKI siguen aplazados en #155.

## F5A — implementación inicial de captura integral (2026-12-09)

El flujo on-demand captura partidas finalizadas con diez participantes únicos
repartidos en dos equipos de cinco. Guarda un único `MATCH` y diez filas
`PARTICIPANT`, con
inventario final, spells, runas, roles/posiciones y relaciones derivadas por
Team ID; el rival de línea solo se asigna con una coincidencia de posición
única. Match-V5 timeline se consulta por su endpoint oficial con la caché,
rate limiter y control de concurrencia existentes. La ordenación conserva el
orden de origen cuando hay timestamps iguales; eventos sin timestamp/ID válido
no reciben valores inventados y dejan el timeline incompleto.

La persistencia expone lectura de snapshot completo y estados separados de
detalle/timeline. Partidas completas vigentes se reconstruyen desde DynamoDB sin
volver a descargar el detalle; un timeline incompleto se puede recuperar sin
duplicar filas. Las pruebas focalizadas cubren consulta desde diez identidades,
deduplicación, relaciones, venta/undo/transformación, ties, escritura parcial,
recuperación y condiciones sin AWS/Riot. El estimador local midió 13 WRU de
tabla y 11,574 bytes almacenados para el fixture de diez participantes y dos
eventos; el GSI añade aproximadamente 10 WRU de escritura y almacenamiento
adicional. La lectura eventual estima 1.5 RRU para el snapshot y 0.5 RRU para el
estado META; timeline y valores reales pueden incrementar el coste. No es
medición AWS.

La ingesta real permanece deshabilitada. #114 continúa como bloqueo para datos
Riot reales. IAM Roles Anywhere/PKI permanecen aplazados en #155.

## F4C — entrega IAM v5 y PKI Docker lista (2026-12-09)

El PO suministró el baseline de Identity Center; se generaron la plantilla v5 completa y diff semántico, preservando los ocho statements Provisioner, DataTester, parámetros, outputs, logical IDs y asignaciones. `ValidateTemplate` y `cfn-lint` pasaron. No se desplegó el stack. IAM v5 limita PassRole, tipos de recursos y políticas; el handoff documenta los límites IAM de `CreateRole` trust e `ImportCrl`.

La imagen `improved-train-pki:1.0.0` y el ciclo efímero pasaron pruebas criptográficas completas, incluida la persistencia de revocación al restaurar. Operación y comandos: [handoff F4C](BUILD_INTELLIGENCE_F4C2_HANDOFF.md), [Compose PKI](../docker-compose.pki.yml). No se creó la CA real ni hubo cambios AWS. Por prioridad del PO, IAM Roles Anywhere y PKI quedan aparcados como deuda técnica en #155; no ejecutar las acciones de despliegue/custodia todavía. Siguiente prioridad: F5A mediante conexión temporal del backend con SSO DataTester. Mantener ingesta deshabilitada y #114 como bloqueo de datos reales.

## F4B.4C — integración sintética cerrada

GO para F4B.4. DynamoDB Local y AWS Development aprobaron persistencia,
agregaciones, referencia de 100 eventos y limpieza por clave con verificación
del GSI. Ingesta inicial medida: 111 WRU de tabla, 10 WRU del GSI y 1 RRU en
la consulta de referencia. La conciliación CloudWatch quedó sin acceso.
Ver [resultados y proyección F4B.4C](BUILD_INTELLIGENCE_F4B4C_RESULTS.md).
#114 mantiene el bloqueo para datos reales.

## F4B.4B — ejecución AWS sintética

El harness pasó con DataTester en Development y confirmó limpieza por claves;
la telemetría agrega capacidad y omite limpieza/reintentos, por lo que F4B.4
continúa NO-GO. Ver [resultados F4B.4B](BUILD_INTELLIGENCE_F4B4B_AWS_RESULTS.md).

## F4B.4A — harness de integración

Harness de pruebas sintéticas aislado para DynamoDB Local y Development, con
AWS opt-in y validación STS. La ejecución AWS no se ha realizado; #114 sigue
bloqueando datos reales. Uso y recuperación: [harness F4B.4A](BUILD_INTELLIGENCE_F4B4A_HARNESS.md).

## F4B.4 — comprobación parcial de AWS

La infraestructura Development está activa y se verificaron TTL, PITR, capacidad,
tags e identidades SSO. Build y pruebas backend/Local pasan. El harness AWS y
las pruebas sintéticas reales siguen pendientes; ver
[estado F4B.4](BUILD_INTELLIGENCE_F4B4_STATUS.md). #114 mantiene el bloqueo.

Última actualización: 2026-12-08

Checkpoint final previo a F4B: el PO autorizó commits exclusivamente locales.
Los checkpoints de modelos, persistencia, estadísticas y API se compilaron desde
copias del índice sin cambios posteriores y pasaron las pruebas correspondientes.
El inventario original fue respaldado con SHA-256; ver
[BUILD_INTELLIGENCE_CHECKPOINT.md](BUILD_INTELLIGENCE_CHECKPOINT.md).
ResourceMemoryTests es una prueba previamente intermitente: la causa original
no está demostrada. #114 sigue bloqueando activación. F4B no ha comenzado.

F4A.1 añade TTL epoch configurable, filtros de expiración, límites on-demand de
tabla/GSI y estimación por atributos. Build Release, 138 unitarias, 45 integraciones,
DynamoDB Local, cfn-lint y Compose pasan; el test GC pasó 12 repeticiones tras
aislar la pila del análisis. Checkpoints propuestos, mediciones y límites en
[BUILD_INTELLIGENCE_HARDENING.md](BUILD_INTELLIGENCE_HARDENING.md). No hay commits
ni F4B, AWS/Riot o frontend; #114 mantiene el bloqueo.

## BUILD-INTEL — primera fase backend aislada (2026-12-08)

Se creó el worktree `/tmp/improved-train-build-intel` sobre `origin/main`
`6b45220`, en la rama `feature/build-intel-dynamodb`; el checkout
`release/release-07-rc` conserva sus cambios UX y no fue modificado. La primera
fase de #114–#120/#134 añade contratos `build-v1`, normalización Match-V5 para
participantes, perks, hechizos, objetos, rol y timeline opcional, repositorio
DynamoDB desacoplado y plantilla CloudFormation declarativa. La feature flag
está apagada por defecto; no se aprovisionó AWS, no se activó ingesta/backfill,
no se hizo push/merge y no se modificó frontend.

La matriz y el plan están en
[`docs/BUILD_INTELLIGENCE_DYNAMODB.md`](BUILD_INTELLIGENCE_DYNAMODB.md). La
revisión oficial consultada de Riot exige registro/auditoría, boilerplate
visible, HTTPS y secreto protegido, y prohíbe desanonimizar jugadores ocultos o
dar ventaja injusta; completar #114 queda pendiente antes de conectar ingesta.
Restore y suite backend pasan; la plantilla no se ejecutó contra AWS.

## BUILD-INTEL — fase 2: integridad local (2026-12-08)

En la misma rama se completó el procesamiento sintético de timelines: compras,
ventas, undo, destrucción, transformaciones y upgrades tienen orden estable,
metadatos de completitud y reconstrucción neta separada del inventario final.
El repositorio DynamoDB ahora abstrae el cliente low-level, aplica condiciones
para reemplazar solo registros incompletos, retry con backoff/jitter, fallos
parciales, límite de tamaño, consulta GSI paginada y telemetría sin PUUID.
Las pruebas usan un emulador determinista compatible con las operaciones
ejercitadas; no hay DynamoDB Local instalado (falta Java) y no se contactó AWS.

Se añadió un motor estadístico interno y no expuesto que segmenta estrictamente
por parche/campeón/rol/cola y calcula frecuencias, muestra, win rate y Wilson
95%. CloudFormation incluye políticas IAM runtime/provisioning separadas; no se
adjuntan ni se aprovisionan. La feature flag sigue apagada y #114 continúa
bloqueando la ingesta real.

## BUILD-INTEL — fase 3: API histórica y preparación local (2026-12-08)

Se añadió el contrato interno `GET /api/v1/builds/champions/{championId}` con
vistas parametrizadas y `GET /api/v1/builds/patches`, proveedor de versiones
desacoplado, caché segmentada por parche/vista/filtros y límite de paginación.
La API y DynamoDB permanecen fail-closed por defecto; las pruebas activan la API
solo en un host de integración con datos sintéticos. OpenAPI y ejemplos para Echo
UI están en [`docs/BUILD_INTELLIGENCE_API.md`](BUILD_INTELLIGENCE_API.md).

El script `scripts/test-dynamodb-local.sh` usa exclusivamente la imagen oficial
fijada `amazon/dynamodb-local:2.6.1`, puerto 18000, red Compose propia y
credenciales ficticias. La prueba crea y elimina una tabla/GSI temporal en el
emulador; no reproduce IAM, throttling, capacidad ni consistencia de AWS real.
CloudFormation fue validado con cfn-lint en contenedor aislado, sin AWS CLI,
ChangeSet ni despliegue. #114 sigue siendo bloqueo de activación y no hubo
llamadas a Riot, AWS, ingesta, backfill, recomendaciones, commit, push o merge.

## BUILD-INTEL — fase 4A: preparación AWS sin conexión (2026-12-08)

Se auditó el inventario completo de fases 1–3 y la rama continúa en
`6b452208a3aa`, sin commits locales. `origin/main` apunta a la misma base; Echo
UI permanece en el worktree `/data/projects/improved-train` sobre
`release/release-07-rc`, que no fue modificado. No hay archivos frontend,
secretos, perfiles AWS ni variables AWS en el worktree/host.

La plantilla usa como candidatos `us-east-1`, stack
`improved-train-build-intel-dev` y tabla `improved-train-builds-dev`, pero no se
crearon recursos. AWS CLI no está instalado; Docker 29.1.3 y
`AWSSDK.DynamoDBv2 4.1.0.4` están disponibles. El procedimiento personal,
credenciales temporales, costos por escenarios, retención sintética de 30 días,
rollback y limpieza de `Retain` están en
[`docs/BUILD_INTELLIGENCE_AWS_PREPARATION.md`](BUILD_INTELLIGENCE_AWS_PREPARATION.md).

No se ejecutó STS ni ninguna llamada AWS autenticada. #114 sigue bloqueando
datos Riot reales, ingesta, backfill y exposición pública.

## ECHO-INVENTORY-FIX — botas verificadas por posición


El historial propaga `teamPosition` de Match-V5 hasta el Home. Solo se
renderiza la posición adicional si la fila indica `BOTTOM`, el ID de misión
es válido y el catálogo Data Dragon marca ese objeto con la etiqueta
`Boots`. Si el catálogo está cargando o no clasifica el ID, quedan las siete
posiciones normales. No se usa el campeón ni `individualPosition` para
inferir el rol. Validado en 133 pruebas frontend y 203 pruebas .NET, y en
Chromium con cinco roles simulados a 1440 y 390 px. Revisión local, todavía
sin desplegar.

## ECHO-INVENTORY-FIX — versión previa del slot extra

El inventario añade una primera posición solo con un ID adicional válido de
la API. Usa el nombre del catálogo, y conserva un marcador mientras carga o
cuando el ID no figura en él. Los seis slots principales y el trinket
mantienen su orden. Suite web 132/132, lint, type-check y build aprobados.
Chromium validó cinco inventarios simulados en escritorio y móvil, incluyendo
tooltip por foco y toque. Base integrada del sandbox: `c6e0d47`.

## ECHO — encabezado compacto del historial (2026-12-09)

El bloque de partidas recientes ya no muestra el eyebrow «HISTORIAL». El título
usa los tokens tipográficos de la tarjeta de campeones; filtros Echo y contador
se comparten en una fila compacta, con wrap en tablet y disposición vertical en
móvil. Las reglas se limitan a la tarjeta de historial. Prueba focalizada,
suite frontend (115/115), lint, type-check, build, Compose config y diff-check
pasaron. Web del sandbox publicada en 8082 (HTTP 200, contenedor healthy); API
healthy y sin recrear. 8080/8081 responden HTTP 200 y conservan sus contenedores.
Las capturas visuales de este ajuste del Home no se generaron en la validación
anterior; la revisión visual manual de la tarjeta de historial sigue pendiente.

## ECHO-MATCH-REDESIGN-01 — Resumen de partida (2026-12-09)

Trabajo aislado en `feature/echo-match-redesign-01`, basado en la revisión
ECHO-HISTORY-FIX. Se compactó el encabezado y la tarjeta principal, se aplicaron
badges Echo a resultados/cobertura, se organizaron los equipos en dos columnas
desktop y filas responsive, y se consolidó el estado repetido de «sin
coincidencias» por equipo con los nombres asociados. No se alteró el cálculo de
relaciones ni la respuesta API. Prueba de Match Detail: 13/13; suite web:
116/116; lint, type-check, build y diff-check aprobados. Chromium aislado
capturó 1672/1366/1024/768/390 con fixtures sintéticos; no hubo errores JS ni
overflow horizontal. Evidencia y medidas: [capturas ECHO-MATCH-REDESIGN-01](releases/echo-match-redesign-01-captures/README.md).
El sandbox 8082 sirve esta rama con web/API healthy. Se reconstruyó únicamente
la web, conservando el Home pendiente y el contenedor API; 8080/8081 no se
tocaron. El build informa una advertencia de trazas fuera de
`outputFileTracingRoot` al usar el enlace local de dependencias.

## ECHO-HISTORY-FIX — sandbox

Rama fix/echo-history-boots-tooltips: botas dedicadas primero y trinket al
final, cierres de tooltips por salida/foco/Escape/scroll. Suite 115/115.
El aparente bloqueo era la inspección de un nodo DOM en una aserción de cierre
incorrecta tras Tab; el siguiente botón abría su tooltip correctamente.
Detalle en [ECHO_HISTORY_FIX.md](design/ECHO_HISTORY_FIX.md).
Publicación limitada a sandbox 8082 y PR Draft, pendiente de aprobación PO.

## ECHO-HOME-FIX — revisión pendiente (2026-12-09)

Corrección aislada del encabezado y del PUUID de Spectator-V5 desde main,
sin incorporar PR #150/#151 ni parches locales del historial. Preview
independiente en 8083; 8080/8081/8082 conservados. Frontend 115 pruebas y
.NET 198 pruebas aprobadas. Consulta real bloqueada por HTTP 403 en
Account-V1/americas: no confirma plataforma ni partida de la cuenta.
Informe, evidencia y siguiente paso: [ECHO_HOME_FIX](releases/ECHO_HOME_FIX.md).

## Consolidación Home final — RELEASE-07

El PO aprobó el diseño y autorizó PR/merge a main, sin despliegue. La rama
`release/project-echo-home-final` consolida el frontend aprobado en un
worktree separado; excluye infraestructura, DynamoDB y persistencia ajena.
El informe de alcance, validación y rollback está en
[`PROJECT_ECHO_HOME_FINAL.md`](releases/PROJECT_ECHO_HOME_FINAL.md).
PR #149: corregida la expectativa de teclado que asumía 12 Tabs pese a los
controles nuevos del shell. La aserción conserva identidad de foco y ahora
produce un diagnóstico conciso sin inspeccionar árboles React/DOM completos.
Suite frontend: 109/109, lint, tipos y build aprobados. .NET de consolidación:
132 unitarias y 35 integración. Merge sujeto a checks y revisión del PR.
Los despliegues permanecen sin cambios.

Última actualización: 2026-11-04

## UX-MATCH-HISTORY-01 — inventario en revisión

La candidata agrega `itemIds` opcional, con siete slots del participante consultado en Match-V5, y presenta el inventario de partidas recientes mediante catálogo localizado y sprites Data Dragon cacheados. Los datos ausentes permanecen desconocidos; no se agregan consultas Riot. La preview sigue en la versión anterior; falta validación visual y autorización antes de actualizarla.

## Perfil — tarjetas de jugadores coincidentes

Cambios locales sin commit en `release/release-07-rc`: tarjetas horizontales, contadores accesibles y localizados, aviso de equipo desconocido y enlaces históricos conservados. La preview real ejecuta el build `Te1ky6u2_RAwk8d7oCEGn`; validación visual responsive pendiente.

## RELEASE-07-RC — candidata incompleta

Worktree persistente `release/release-07-rc` en `/home/dokker/.local/state/improved-train-release-07-rc`, base #108 `8a4ff63`, integra cambios locales UX-MATCH-01, UX-PLAYER-01 y UX-LIVE-01 sin commit. Next 16.4.5; 98 pruebas frontend, lint, tipos y audit de producción aprobados. CI, imagen y revisión visual pendientes por espacio insuficiente y falta de navegador. Ver [checkpoint](SESSION_CHECKPOINT.md). Sin despliegue.

## INTEGRATION-02 — reconciliación aislada en revisión

Rama local `integration/integration-02-ux` en `/tmp/improved-train-integration-02`, basada en el HEAD `8a4ff63` de #108. Conserva i18n y la presentación prudente de relaciones de #108; incorpora navegación conjunta de campeón y nombre y ajustes responsive del dashboard de UX-MATCH-01 y UX-PLAYER-01. El checkout original conserva sus cambios y tiene respaldo verificado. Las pruebas focalizadas (44), lint, type-check y build frontend aprobaron. La revisión visual en 390/768/1440 está pendiente por falta de navegador; ver [checkpoint](SESSION_CHECKPOINT.md). La rama no está publicada ni desplegada.

## T04.7.3 / RELEASE-07 — candidata integrada

La rama aislada `integration/t04-7-2-i18n-relationships`, desde `origin/main` `6b45220`, integra PR #106 (T04.7) y #107 (T04.6.4) conservando sus historias. El código validado está en `d79f54b2c3f8d724327ee58d3278e9fa21f666d4`; el PR integrado [#108](https://github.com/D0kker/improved-train/pull/108) está abierto como Draft hacia main. Las etiquetas de grupos y el historial con owner están localizados en ES/EN/PT-BR; fixtures Chromium/Playwright recorrieron Home, dashboard, análisis y partida activa en 390/768/1440, además de análisis 320/1024. 94 pruebas frontend, lint, TypeScript, build, audit producción cero, Compose y Prettier dirigido pasaron. CI del PR #108 aprobada en [41924673235](https://github.com/D0kker/improved-train/actions/runs/41924673235) para el SHA documental `f9d267b`; la primera ejecución había registrado un test .NET de cancelación transitorio que pasó al repetir. Contraste focalizado documentado; no se declara conformidad WCAG integral. Capturas: [índice T04.7.2](releases/t04-7-2-captures/README.md). Plan: [RELEASE-07](releases/ECHO_RELEASE_07_PLAN.md), informe [T04.7.2](T04_7_2_INTEGRATION_REPORT.md). No existen cambios backend, main ni runtime; #105, #106 y #107 siguen abiertos.

## T04.6.4 — relaciones visibles en equipos

Trabajo aislado `feature/t04-6-4-inline-relationships` desde `origin/main` `6b452208a3aa0ed9b8ea7a94fe51b7ca32cd50bb`. Las filas presentan grupos aportados por el contrato, coincidencias relativas al owner y aliados anteriores, conservando cobertura e identidades ambiguas. No modifica backend ni consultas Riot. Validación: 86 pruebas, lint, tipos, build, audit producción cero y Compose; Chromium con fixtures en cinco anchos sin overflow. Axe dejó contraste inconcluso, pendiente de revisión adicional. Detalle: [T04.6.4](T04_6_4_INLINE_RELATIONSHIPS.md) y [capturas](releases/t04-6-4-captures/README.md).

## T04.7 — internacionalización en implementación

Rama aislada `feature/t04-7-i18n`, creada desde `origin/main` `6b452208a3aa0ed9b8ea7a94fe51b7ca32cd50bb`; PR #105 de documentación continúa pendiente y no se incorporó a esta base. PR T04.7 [#106](https://github.com/D0kker/improved-train/pull/106), Draft, CI run [41781834674](https://github.com/D0kker/improved-train/actions/runs/41781834674) aprobada. Se adopta `next-intl` con URLs existentes sin prefijo: cookie explícita `echo-locale`, después `Accept-Language` soportado, y `es` como fallback. Está implementada traducción tipada en ES/EN/PT-BR para Home/búsqueda, dashboard, clasificación, análisis, partida activa y componentes compartidos; formatos regionales, mensajes seguros de error y selector accesible. Validación local: 88/88 pruebas frontend, lint, TypeScript, build, Compose, diff-check, Prettier en archivos modificados y audit de producción (cero vulnerabilidades) aprobados. `npm run format:check` global detecta seis archivos previos sin cambios en esta rama. No se encontró navegador disponible, por lo que falta revisión visual real y capturas sintéticas; estado `REVIEW_REQUIRED`. Informe: [T04.7](T04_7_INTERNATIONALIZATION.md). Sin cambios de backend, API Riot, main o runtime.

## T04.6 — integrada y RELEASE-06 desplegada

El PO autorizó integrar los PR #102, #103 y #104, y el registro documental #105 confirma el despliegue de web RELEASE-06 sobre main `6b45220`, manteniendo API RELEASE-05. PR #102 (diseño) fue integrado mediante `97b1c20`; PR #103 (implementación) mediante `61bf116`. La implementación incluye resumen, equipos tintados azul/coral, owner dorado, relaciones históricas, grupos prudentes y cobertura. Compatible con API RELEASE-05; sin cambios en backend ni contratos. T04.6.2: Chromium con fixtures en 320/390/768/1024/1440, sin overflow; contraste focalizado texto mínimo 7.62:1 y foco 3.06:1, sin certificar WCAG integral. CI del HEAD de implementación aprobada, 81 pruebas frontend; auditoría de producción sin vulnerabilidades, con 16 moderadas y 1 alta en árbol completo de desarrollo. Capturas actuales: [T04.6.2](releases/t04-6-captures/t04-6.2/). El registro de despliegue es [PR #105](https://github.com/D0kker/improved-train/pull/105); su documentación queda pendiente de integración. Plan: [RELEASE-06](releases/ECHO_RELEASE_06_PLAN.md).

## T04.11 — refinamiento UX y clasificación (rama de revisión)

Desde main `22d1152`, rama `feature/t04-11-dashboard-ux-ranked`, se añade consulta League-V4 por PUUID independiente, caché temporal de cinco minutos y degradación segura. Perfil compacto, recurrentes con miniestadísticas y partidas compartidas legibles, KDA visible en historial sin expansión redundante. Fórmulas, métricas y campeones aprobados permanecen. [Informe T04.11](T04_11_DASHBOARD_UX_RANKED.md). Validación local:166 pruebas.NET y68 frontend aprobadas, builds/formato/lint/tipos/Compose; audit producción cero. Capturas y axe en cinco anchos sin infracciones detectadas (contraste incompleto/manual pendiente). Un aviso high transitivo de desarrollo en Zod queda en TODO. Sin merge ni despliegue. Las secciones inferiores conservan el contexto histórico previo a la integración de RELEASE-04.

## T04.10.3 — refinamiento visual pendiente de aprobación

Sobre PR #97 se optimiza cabecera, fecha/región, grilla de siete métricas y campeones horizontales, conservando lógica y contratos. [Informe](T04_10_3_DASHBOARD_VISUAL_REFINEMENT.md), [comparación visual](releases/release04-captures/t04-10-3/README.md) y [publicidad futura documental](T04_10_3_AD_PLACEMENT_PROPOSAL.md). 59 pruebas frontend, lint/tipos/build y audit producción cero; validación Chromium con fixtures en cinco anchos. Se corrigió una cifra dividida en tablet y se añadió comprobación de una línea para valores. READY_FOR_REVIEW, PR Draft; aprobación visual del PO y contraste/asistiva pendientes. La imagen web b551f43 es anterior al refinamiento y deberá reconstruirse antes de un futuro despliegue autorizado. Sin cambios de backend, main, secretos ni servicios.

## T04.10.2 — candidata lista para revisión del PO

Se realizó validación real Chromium/Playwright aislada con datos/assets sintéticos en 320/390/768/1024/1440, sin Riot ni cambios de producción. Cabecera, rendimiento 5→10, relaciones, filtros, expansiones, cobertura y reintentos comprobados; 16 capturas en [índice visual](releases/release04-captures/README.md). Pruebas repetidas: 130 .NET (3 opt-in omitidas), 55 frontend, builds, formato, lint, tipos y audit producción cero. Axe sin infracciones detectadas, con contraste incompleto pendiente de revisión manual. [Plan actualizado](releases/ECHO_RELEASE_04_PLAN.md): READY_FOR_REVIEW; #97 sigue Draft esperando aprobación visual del PO. Sin correcciones funcionales demostrables, merge a main ni despliegue. Las notas anteriores de preparación se conservan debajo como historial.

## RELEASE-04 — candidata integrada, revisión visual pendiente

PR #98 se fusionó únicamente en T04.10 mediante `b551f4312b63af66717de6b6271ec2c190154729`; PR #97 sigue abierto/Draft hacia main. Se repitieron pruebas combinadas (130 .NET y 55 frontend) y una matriz DOM adicional de cuatro combinaciones API/web. Despliegue recomendado API primero por contrato aditivo. Plan y evidencias: [RELEASE-04](releases/ECHO_RELEASE_04_PLAN.md). Estado REVIEW_REQUIRED: no hay navegador disponible y la revisión visual del PO sigue pendiente. No se hizo merge a main, despliegue ni reinicio de servicios. La información anterior de T04.10/T04.10.1 que sigue abajo conserva su contexto histórico de implementación.

## T04.10.1 — contratos aditivos de dashboard

Rama hija `feature/t04-10-1-dashboard-data-contracts`, desde PR #97 `d010b98`, aún abierto/draft. Match-V5 ya disponible alimenta evidencia por fila y el ícono histórico del owner; no agrega llamadas Riot API. Relaciones deduplicadas por Match ID/PUUID con enlaces compartidos reales. Detalle, compatibilidad y pruebas en [T04.10.1](T04_10_1_DASHBOARD_DATA_CONTRACTS.md). No hay merge ni cambios de servicios/secrets.

## T04.10 — implementación para revisión

Rama `feature/t04-10-competitive-dashboard`, base `main` `2c67fe5`. El PO aprobó cambiar el rendimiento del dashboard a todas las partidas válidas cargadas. No cambia el resumen del backend ni el análisis profundo. Relaciones por ventanas disjuntas disponibles; asociación jugador→Match IDs ausente, pendiente de contrato futuro. Ver [informe](T04_10_COMPETITIVE_DASHBOARD.md). Validaciones: 49/49 pruebas, lint, tipos, build y audit de producción aprobados. Límites del contrato documentados; no se declara completada la navegación a partidas compartidas. Sin cambios de runtime; el registro inferior es histórico de la base.

## Estado vigente — RELEASE-02 / T04.5

- `main` parte de RELEASE-02: PR #93 se integró mediante merge `1a8ae443`; API y web están desplegadas con smoke/readiness aprobados. El informe y los digests están en [RELEASE-02](releases/ECHO_RELEASE_02.md).
- PR #94 (`docs/release02-deployment-record` → `main`) es un seguimiento documental todavía abierto en esta revisión de main; sus cambios no pertenecen al código base de T04.5.
- T04.5 trabaja en `feature/t04-5-player-dashboard`, creada desde `origin/main` `1a8ae443678b13f3e56c31e388df3624860ab051`, en `/tmp/improved-train-t04-5`.
- El dashboard presenta identidad/región, resumen inicial de hasta cinco partidas, estado independiente de partida activa, cobertura e historial. `loadMoreMatches` y los contratos no cambian. Hallazgos, validaciones y límites visuales: [T04.5](T04_5_PLAYER_DASHBOARD.md).
- Estado al inicio del sprint: Node 24.18.0/npm 11.16.0, Next 16.4.2. No se modificó backend, dependencias, secrets ni runtime; no hubo llamadas a Riot ni despliegue.

El registro detallado bajo esta sección conserva notas de sprints anteriores; cuando discrepe con el estado vigente de arriba o los informes de sprint, esos pasajes son históricos.

## RELEASE-02 — integración aislada

- Rama `release/echo-v2`, worktree `/tmp/improved-train-release-echo-v2`, creada desde `origin/main` `6b5f088`. Commit de integración `0db73581f4c2c3bb7f7cf028866273cc5eab9f98`; integra el merge T03.6 ya revisado en `release/echo-staging` (#87), manteniendo T04.1–T04.4 de `main`.
- No hubo conflictos de código; se resolvieron `docs/PROJECT_CONTEXT.md` y `docs/TODO.md` preservando la continuidad más reciente. Evidencia, validaciones, riesgos y rollback: [RELEASE-02](releases/ECHO_RELEASE_02.md).
- Restore/build/test/format .NET en SDK10 ARM64 pasaron; 126 tests aprobados, 3 opt-in omitidos. Frontend: 40 tests, lint, types y build pasaron; audit producción cero, audit completo un high dev-only de Zod.
- Imágenes ARM64 compilaron y un smoke API/web aislado pasó sin Riot. El run de GitHub Actions `40465130308` pasó `web`, `dotnet` y `containers` (build de Compose en runner Ubuntu x64) para el HEAD `3924478`; se publica una actualización documental y se confirmarán los checks sobre su HEAD final.
- [PR #93](https://github.com/D0kker/improved-train/pull/93) está abierto, limpio y no fusionado; estado listo para revisión. Merge/despliegue esperan autorización explícita.
- El stack existente permanece intacto: API T03.5 y web T04.4 healthy (sin mounts, puerto web 8081); Redis está detenido y su volumen persistente se conservó. No se fusionó a `main` ni se desplegó.
- PR #89 permanece abierto como draft; RELEASE-02 contiene su trabajo útil y T04.3/T04.4 más recientes. Recomendar revisar su cierre como sustituido; no cerrarlo automáticamente.

## Continuidad actual T04.3

- T04.3 parte de `feature/t04-2-ux-corrections` (`2eb547e5c677b2f77baf99d6fc92134d2df82c39`) en un worktree aislado; su rama es `feature/t04-3-design-system`.
- Se añadieron tokens semánticos, componentes presentacionales y galería `/design-system`, sin modificar contratos, llamadas de API ni distribución funcional de las cuatro rutas. La galería queda oculta en producción salvo `ENABLE_DESIGN_SYSTEM_GALLERY=true` en runtime.
- Ver detalle y validación en [T04.3](T04_3_DESIGN_SYSTEM.md). La prueba visual en navegador permanece pendiente porque no hay browser de pruebas disponible. El triage npm dejó 5 avisos high únicamente en el árbol de lint; Next 16 se actualizó a 16.4.2, sin degradaciones ni `--force`.
- Rama publicada en `origin/feature/t04-3-design-system`; commit inicial `60ede464a07afeaaeae076964eac2ed819a61bba`; [PR #88](https://github.com/D0kker/improved-train/pull/88) fue integrado en T04.2. La rama T04.3 conserva head `a7cec40b77b9f98ffdd86adb4e3248c2fc7183f8`, elegido como base de T04.4.

## Continuidad actual T04.4

- Worktree aislado: `/tmp/improved-train-t04-4`, rama `feature/t04-4-home-redesign`, base exacta `origin/feature/t04-3-design-system` (`a7cec40b77b9f98ffdd86adb4e3248c2fc7183f8`). No se modificaron checkout T03.6 ni `release/echo-staging`.
- La Home usa variante Search First, `SiteHeader`, `Container`, `Card` y `Button` existentes. Conserva búsqueda/configuración de región; los textos de Home y formulario son configurables por props. Evidencia, pruebas y límite de validación visual: [T04.4](T04_4_HOME_REDESIGN.md).
- Build Next 16.4.2 y 35 pruebas DOM aprobaron; `npm audit --omit=dev` reportó cero vulnerabilidades. El audit completo encontró un high de desarrollo en Zod transitivo del plugin ESLint; no se cambió el lockfile. No hubo navegador para capturas/validación visual. T04.4 no incluye contratos ni cambios de backend.
- Rama `origin/feature/t04-4-home-redesign`, HEAD previo al merge `cedf6212957f7ebbff5e7dd85debfaadaa6c5ad6`; [PR #90](https://github.com/D0kker/improved-train/pull/90) integrado a `main` el 2026-10-25. El merge incorpora T04.1–T04.4 (frontend y documentación), sin API/worker ni T03.6. La PR #89 continúa draft e independiente.

## Despliegue vigente

- El despliegue se construyó desde el merge de PR #90, commit `8f27b1f61130263ac6586a5edd3591422328d632` (HEAD de `main` en ese momento). PR #91 añadió solo documentación; la comparación de `apps/web` entre ambos HEADs fue idéntica, así que la imagen desplegada corresponde al código web vigente.
- Imagen desplegada: `lol-network-analyzer-web`, digest `sha256:66f3e18a13d09bd1e34dc0f7325a00239b2577e0a7c2902ae9e2d66a04817b17`; contenedor healthy desde `2026-10-25T23:41:20Z`, publicado en `8081`.
- Smoke checks locales: `GET /` devolvió 200 y contenía “Cada partida tiene una historia”; `GET /api/health` devolvió 200 con `healthy`.
- API no se recreó: sigue healthy con digest `sha256:2eb828149a7afe2a43b07eeef6903bc334597581c32c0bac65b439124d2e62dc` y arranque `2026-10-19T00:29:47Z`. No se hicieron llamadas a Riot.
- Compose reportó `lol-network-analyzer-redis-1` como huérfano. Se dejó intacto; no se retiraron recursos existentes.

## Propósito

PROJECT ECHO analiza partidas terminadas de League of Legends para mostrar encuentros, familiaridad e inferencias prudentes de posibles premades. PUUID es la identidad interna; Riot ID es mutable. Nunca revelar identidades ocultas ni presentar una inferencia como relación verificada.

## Checkout actual: RELEASE-01 publicado en staging (sin desplegar)

- Rama de integración: `release/echo-staging`, worktree aislado `/tmp/improved-train-release-echo-staging`; merge T03.6 `5f7838a`, snapshot de código `e7b2ca5`, con documentación de release posterior. Cuatro conflictos frontend resueltos; no quedan conflictos. Informe: [RELEASE-01](releases/ECHO_STAGING_01.md).
- Refs verificadas 2026-10-19: T03.5=`eed0129`; T04.2 avanzó a `002cbb4` por merge posterior T04.3, explícitamente excluido de staging. PR #86 y #87 están merged; PR #89 está OPEN/Draft hacia `main`.
- CI del SHA de staging validado más reciente `60558d6` aprobó `web`, `dotnet` y `containers`. Staging está lista para pruebas controladas, pero no se desplegó ni se hizo merge a `main`.
- Audit npm detectó 1 crítica y 2 altas en Next/sharp/source-map-js. El análisis no halló uso de los vectores concretos revisados; actualizar y re-auditar antes de exposición pública.

- Rama histórica de T03.6: `feature/t03-6-resource-protection`; PR #86 se integró en T03.5 (`eed0129`) y después en staging mediante PR #87/merge `5f7838a`. La base incluye T01/T02/T03/T03.5.
- T03.6 conserva los dos flujos y sus ventanas. Añade una admisión FIFO única (8 activos/16 cola), espera de cola5s, cuota por IP de conexión20 tokens/20por minuto y máximo1024 clientes; detrás de Next los usuarios comparten la IP/cuota del proxy. No se confía en XFF ni Forwarded.
- El mismo limiter singleton Riot incorpora ventanas configurables y headers app/método, además de concurrencia3, Retry-After y backoff. Estado solo local al proceso, sin coordinación entre réplicas. Las cuotas del proveedor simulado se elevan solo en benchmarks aislados, no en runtime.
- Métricas ampliadas: admisión, rechazos, espera, cancelación, stages, caché, CPU/working set/GC. Caché conserva cotas4096/64MiB estimados, evita array UTF-8 explícito al estimar y single-flight revalida caché tras un miss tardío. No se cachean resultados funcionales.
- Timeout API validado5–180s incluyendo cola/retries; navegador200s y Next210s. Acciones manuales, paginación y navegación propagan cancelación y no hacen retry automático.
- Frontend Next.js 16/React 19/TypeScript; API ASP.NET Core .NET 10. Clean Architecture ligera con calculadores puros reutilizados de T03.
- El runtime de la API ya no registra DbContext, repositorios, Redis, AnalysisJobs, Channel ni BackgroundService. No requiere base de datos.
- Búsqueda: `GET /api/v1/players/by-riot-id/{gameName}/{tagLine}/analysis` resuelve Riot ID y devuelve cinco partidas, resumen y cobertura en una respuesta.
- Partida seleccionada: `POST /api/v1/matches/{matchId}/analyze`, con owner PUUID y plataforma opcional, obtiene el objetivo independientemente de la búsqueda; consulta cinco históricas del owner y tres de cada otro participante, con filtro temporal `endTime` y comprobación final de fechas.
- La respuesta mantiene la asociación participante/historial; deduplica Match ID y calcula únicamente sobre la unión elegible de esa solicitud. Objetivo y futuro quedan fuera de la evidencia.
- Caché opcional de respuestas Riot: IDs 2 minutos, detalles 60 minutos, identidades 30 minutos; 4096 entradas y presupuesto estimado de 64 MiB. No se guardan resultados funcionales de análisis ni se exige una caché precargada. `Cache:Enabled=false` permite desactivarla.
- Single-flight comparte llamadas pendientes; cancelar un consumidor no cancela a los restantes. Al desaparecer todos se cancela la operación compartida. Un único rate limiter por proceso conserva concurrencia, Retry-After y backoff acotado.
- Budget HTTP de análisis 180 s, proxy Next.js 210 s, petición Riot 10 s, máximo 1 MiB por respuesta Riot, petición propia 64 KiB. Los timeouts y la cobertura incompleta se muestran explícitamente.
- El frontend ya no encadena sync/summary/known-players. Búsqueda y análisis usan sus respuestas autocontenidas; historial adicional se consulta en bloques de cinco. No hay rediseño visual.
- Los endpoints de jobs, schedules, sync y red global retornan 410 con instrucciones de migración. Se conservaron aliases de lecturas que pueden obtener sus datos sin estado previo.
- `apps/api/tests/LolAnalyzer.Legacy` compila los repositorios/EF/Redis históricos exclusivamente para regresiones y benchmarks. El worker antiguo sigue como código de referencia, fuera de Compose y de la cadena de dependencias de la API; no debe activarse como parte del runtime stateless.
- El artefacto API se prueba expresamente para excluir dependencias EF Core y StackExchange.Redis.
- Detalles, contratos, pruebas, métricas reproducibles, riesgos y límites: [T03.5](T03_5_STATELESS_ARCHITECTURE.md).
- Auditoría, validaciones, perfil CPU, 40 escenarios de carga aislada y límites de T03.6: [protección de recursos](T03_6_RESOURCE_PROTECTION.md). Build Release pasó sin warnings/errores; 105 unitarias y 21 integración aprobadas, formato y perfil opt-in aprobados. T03.6 se integró vía PR #86 y luego en staging mediante #87. Run RELEASE-01 `39210831898` pasó `web`, `dotnet` y `containers`; el PR de revisión #89 está Draft.

## Estado operativo separado del código

RELEASE-01 no verificó el estado actual de contenedores por la restricción de acceso al socket Docker; `3afd6c6` es la última versión documentada, no confirmación del runtime actual.

El PO autorizó explícitamente desplegar T03.5 después de la entrega sin despliegue. El 2026-10-18 a las 19:29 (Panamá; 2026-10-19 00:29 UTC) se construyeron y recrearon únicamente API/web desde `f14f328` (código `3afd6c6`), manteniendo el puerto 8081 y la misma clave Riot de runtime. No hubo merge del PR ni cambios de secretos.

- API: imagen `sha256:2eb828149a7afe2a43b07eeef6903bc334597581c32c0bac65b439124d2e62dc`, arranque `2026-10-19T00:29:47.350757351Z`, healthy.
- Web: imagen `sha256:471b29ea96b01f618d73f6d0612b186e4cc7f83b23cfbf3cfd85493e726396e7`, arranque `2026-10-19T00:29:53.71342093Z`, healthy; imágenes en ejecución coinciden con las construidas.
- `/` 200, `/api/health` 200/healthy y readiness de API saludable. Proxy frontend→API confirmado: endpoint retirado de jobs 410 y POST analyze con owner ausente 400, sin llamadas a Riot.
- El artefacto en ejecución no contiene dependencias EF Core ni StackExchange.Redis. Compose advirtió de un contenedor Redis heredado huérfano; no se eliminó ni se tocaron recursos ajenos a API/web.
- Comando: `WEB_PORT=8081 docker compose build api web` seguido de `WEB_PORT=8081 docker compose up -d --no-build --wait --wait-timeout 180 api web`; configuración validada previamente sin imprimir secretos.
- Estas comprobaciones no certifican validez actual de la clave ante Riot ni un análisis completo con datos reales; no se consumió cuota en los smoke tests.

## Validación y publicación

- Se ejecutan pruebas con Riot simulado; jamás consumir cuotas reales en CI.
- Fixtures cubren el análisis directo sin búsqueda previa, dos análisis aislados, cinco/tres por participante, temporalidad, deduplicación, caché vacía/expirada/desactivada, fallos parciales, 429, cancelación y límites de memoria/payload.
- Benchmark opt-in `RUN_STATELESS_BENCHMARK=1`: baseline EF InMemory T03 y flujo stateless, 12 muestras después de calentamiento, con Riot simulado. Sus cifras no representan producción.
- Código publicado en `3afd6c611cabd1ccc0d42333cf6a09e4f36c9e34`; [PR #83](https://github.com/D0kker/improved-train/pull/83) abierto hacia `main`, sin merge. La entrega inicial no desplegó; el despliegue posterior autorizado se registra arriba. Los checks web/dotnet/containers de `f14f328` terminaron en success antes de desplegar. Incluye los ancestros de la rama de referencia todavía ausentes de main. Consultar el informe T03.5 para los resultados finales.

## Próximo paso

### T04.1 — auditoría UX/UI documental

- Auditoría independiente desde T03.5 `41ac5ee` en `feature/t04-1-ux-audit`, mediante worktree aislado; no incorpora T03.6 ni modifica su sesión.
- Informe: [T04_1_UX_UI_AUDIT.md](T04_1_UX_UI_AUDIT.md). Inventaría cuatro páginas reales, distingue código no montado y propuestas futuras, y prioriza copy stateless, cobertura, paginación, navegación y validación responsive/accesible.
- Incluye dirección Cyber Arcade, preparación es/en/pt-BR y propuesta de feedback sin implementarlas. Son recomendaciones pendientes de selección del PO, no decisiones arquitectónicas aceptadas.
- Evidencia estática: no hubo navegador disponible, pruebas visuales ni llamadas a Riot. Solo cambia documentación; no despliega ni reinicia servicios. La siguiente implementación debe elegirse por pantalla y coordinar gestión de solicitudes con T03.6 cuando corresponda.
- Publicación de la auditoría mediante PR de `feature/t04-1-ux-audit` hacia `feature/t03-5-stateless-api`; no hacia main. El estado operativo de T03.5 registrado arriba no cambia.

Revisar el PR T03.5 y validar los flujos reales de jugador/partida mediante uso autorizado. El proxy Next local conserva 210 s frente al presupuesto API de 180 s; no se ha hecho prueba de carga contra Riot ni validado otro borde/hosting. Varias instancias siguen necesitando controlar la cuota agregada de la clave; no se implementó coordinación distribuida. Cualquier siguiente despliegue requiere nueva instrucción explícita del PO.

## Historia y decisiones

El contexto anterior se conserva íntegro en [archivo hasta T03](archive/PROJECT_CONTEXT_THROUGH_T03.md). Especificación y sprints anteriores describen decisiones históricas, no requisitos de persistencia actuales. D-042 reemplaza para el runtime las decisiones previas de almacenamiento/jobs; se mantienen los algoritmos, seguridad y cumplimiento. Publicación abierta y monetización continúan pendientes del go/no-go correspondiente.

## BUILD INTEL — PostgreSQL local 8082 (2026-12-10)

- Trabajo preservado en worktree independiente `/data/projects/improved-train-build-intel-postgresql-local`, rama `feature/build-intel-postgresql-local`, partiendo de `origin/main` `83a3e0f`; hereda commits locales de `feature/build-intel-auto-capture` sin modificar aquel worktree.
- Build Intelligence selecciona `BuildIntelligence:Persistence:Provider=PostgreSql`. Ese camino registra Npgsql, migraciones SQL versionadas, readiness PostgreSQL y repositorio relacional/JSONB; no construye cliente AWS ni ejecuta STS. DynamoDB continúa opcional.
- Instancia dedicada PostgreSQL 18.7 con volumen `build-intel-postgres-8082`, red Docker interna `build-intel-postgres-private`, sin puerto host. Cola de ficheros existente permanece en `echo-task113-build-intel-queue`.
- Configuración del despliegue inicial `f45bfaa`: captura real apagada (`SyntheticDataOnly=true`, `RealDataAuthorized=false`); la activación posterior está registrada en “Activación privada de captura real”. PostgreSQL no constituye autorización Riot.
- Archivos Compose y consultas/backup: `infrastructure/deploy/build-intel-8082/`. Secretos locales solo bajo `/run/user/1000/build-intel-postgres` (tmpfs, permisos restrictivos); secretos Riot existentes permanecen en su runtime path sin copiarse.
- La implementación registra partidas, equipos, participantes, timeline, frames, admisiones y ledger de trabajos; PK global Match ID, PK de participante por match/participant y eventos por source order estable. Relaciones se derivan por equipo; PUUID permanece en tabla de jugadores para borrado verificable.
- Desplegado exclusivamente en 8082 desde commit `f45bfaa`; API `build-intel-api:f45bfaa` está healthy y frontend existente `build-intel-web:7ce86be` permanece sin recrear. La URL LAN `http://192.168.100.50:8082/` devuelve HTTP 200 y readiness API es saludable.
- PostgreSQL 18.7 `build-intel-postgres-8082-postgres-1`, volumen `build-intel-postgres-8082`, red privada interna `build-intel-postgres-private`; sin puertos host. Usuario API `build_intel_app` no es superuser. Se conservan volumen de cola `echo-task113-build-intel-queue` y las redes actuales de API/web.
- Configuración inicial: provider PostgreSQL, DynamoDB disabled, Runtime Mode Disabled, ProbeEnabled false, API histórica y backfill apagados. La configuración posterior de captura real se detalla en el registro de activación. El contenedor no lleva credenciales AWS ni montaje `/run/aws`.
- Pruebas sintéticas sin Riot ni AWS: IDs `QA-POSTGRES-20261210` y `QA-POSTGRES-QUEUE-20261210` (diez participantes y un evento cada uno), más `QA-4793d09d5d0c42a8b4ef0f135de91d1f-auto` creado desde el endpoint GET de detalle (diez participantes, 100 compras y un evento de habilidad). Todos están completos y el último tiene ledger `complete`. Se comprobaron consultas repetidas, reanudación de spool y persistencia tras reinicio controlado de API.
- Validación final: 206 unitarias aprobadas; suite de integración con PostgreSQL habilitado: 91 aprobadas y 7 opt-ins ajenos omitidos; Release build sin warnings. Tres pruebas de integración PostgreSQL pasaron contra la DB del volumen; backup `pg_dump` se validó con `pg_restore --list`. Los ocho contenedores fuera de la API objetivo, incluida web 8082, conservaron IDs/imágenes/puertos/montajes/redes.
- Rollback registrado en `/home/dokker/.local/state/project-echo-main-refresh/8082-postgresql-local-api-rollback.compose.json`; instrucciones/consultas en `infrastructure/deploy/build-intel-8082/README.md`. No se hicieron cambios a otros ambientes, AWS, IAM, push ni merge.

## Activación privada de captura real (2026-12-10)

El PO autorizó la captura de partidas finalizadas consultadas en el sandbox
privado 8082 para pruebas privadas de desarrollo, dentro del alcance que el PO
confirma para la clave Riot runtime existente. Esto no es una aprobación de
Riot. #114 sigue abierta para registro/auditoría y publicación comercial. Se
configuran `SyntheticDataOnly=false`, `RealDataAuthorized=true`, retención de
30 días en la cola y PostgreSQL, y cupo de 100 Match ID nuevos al día. Se
conservan deduplicación global, persistencia en segundo plano y spool durable;
backfill, API histórica y monetización siguen apagados. Se verificó binding de
web solo a loopback y `192.168.100.50:8082`; API sin puertos host. El 2026-12-10
una consulta de detalle privada real guardó una partida lógica y diez
participantes en PostgreSQL; runas, inventario final y estadísticas existen
para los diez, en dos equipos. Dos GET directos adicionales produjeron una sola
partida y diez participantes. El detalle está completo, pero Match-V5 Timeline
respondió HTTP 403; la partida conserva `timeline_complete=false` y cero eventos,
y el job durable quedó estacionado tras cuatro intentos. No se siguió
consultando ese endpoint. El motivo exacto del 403 no está confirmado; seguir
la referencia oficial de Riot antes de reintentar. No registrar Match IDs ni
identificadores personales en documentación. Code image sigue `f45bfaa`; el
commit local `f36b80a` aporta flags/manifiesto. Los otros ambientes no se
recrearon; no se usó AWS/DynamoDB.

## Identidad Riot en PostgreSQL (2026-12-10)

Migración 003 añade nombre, tagline y timestamps nullable a players. El UPSERT
usa exclusivamente los campos ya recibidos en Match-V5, conserva valores
conocidos ante nulos/blancos y actualiza updated_at solo al cambiar identidad;
last_seen_at registra la persistencia observada. PUUID sigue siendo PK. Lecturas
reutilizan la identidad almacenada; borrado por PUUID y limpieza de jugadores
huérfanos por retención eliminan también estos campos. No se realizan llamadas
adicionales a Riot. Datos legacy permanecen desconocidos hasta otra observación.

## Cierre PostgreSQL histórico (2026-12-10)

Migración 004: clasificación sintética, índice parcial de expiración y once
vistas estadísticas internas excluyendo sintéticos. Cinco fixtures archivados
en improved_train_fixtures; ocho partidas reales preservadas. Tests exigen DB
_test. Backup previo y restore independiente verificados. Backup diario local
con compresión, SHA256, validación de catálogo, log y retención 14 días.
403 se reproduce hoy en Detail y Timeline con la misma clave/routing; captura
parcial conservada. 401/403 estacionan trabajos sin reactivación automática.
Informe, capacidad, EXPLAIN, recuperación y rollback:
[informe](../infrastructure/deploy/build-intel-8082/FINALIZATION.md).

Rotación Riot solicitada por PO (2026-12-10): secreto actualizado únicamente
en entorno de la API 8082, recreada con imagen 1518290. Readiness y web
verificados. No se consultaron endpoints Riot; trabajos estacionados por
rechazo previo conservados. El archivo temporal de despliegue previo no fue
actualizado; para futuras recreaciones reutilizar el secreto del runtime activo.

Corrección proxy 8082 tras rotación: routes-manifest de Next contenía destino
api:8080 compilado, ignorando API_BASE_URL runtime y resolviendo alias ambiguo.
Se corrigió a build-intel-api:8080 y reinició solo web. Lookup vuelve a 200.
Imagen local preservada build-intel-web:7ce86be-proxyfix, manifiesto operativo
8082-build-intel-web.json actualizado, copia previa 8082-web-before-proxyfix.json.
En próxima compilación web fijar API_BASE_URL durante build, no solo runtime.

Limpieza sintética autorizada (2026-12-10): revisadas nueve tablas en las cuatro
bases locales. Base activa sin fixtures; fingerprints completos de sus nueve
tablas y de la copia restore_test iguales antes/después del borrado. Se borraron
cuatro fixtures de improved_train_test con cascadas y jugadores exclusivos;
quedó vacía salvo cuatro migraciones. Se eliminó improved_train_fixtures tras
verificar cinco partidas exclusivamente QA, ninguna sesión/dependencia adicional.
No se modificaron backups ni copia restore_test (contiene ocho partidas reales).
Once vistas ejecutadas correctamente y ningún job sintético en spool. La captura
real permanece activa y puede incrementar los conteos durante la verificación.

## Timeline/ledger — investigación y correcciones (2026-12-10)

Prueba controlada contra el Match ID de referencia del PO, AMERICAS y header
X-Riot-Token del proceso 8082: Detail y Timeline devuelven 403; repetición
solicitada por PO confirma ambos 403. No se puede afirmar expiración exacta ni
renovar la clave desde el backend; se requiere clave aceptada por Riot. Archivo
temporal anterior difiere del runtime, por lo que recreate-api.py ahora reutiliza
exclusivamente el secreto del proceso activo en memoria, sin leer aquel archivo.
No se reactivan trabajos con 403 hasta corregir autorización.

Correcciones: todos los frames observados (sin muestreo 5 min), coordenadas en
frames/eventos, asociación de killerId cuando sea la única identidad del evento,
marcado de compra revertida por undo y preservación de sourceOrder cero. Un
timeline completo reemplaza atómicamente eventos legacy, con deduplicación por
orden estable y flag de completitud solo al commit. Frame JSONB permite estos
campos sin nuevas columnas. Migración 005 amplía v_champion_build_order y agrega
catálogo de recetas Data Dragon por parche; categorías explican topología de
receta (componente/mejorable, terminal con receta, consumible, trinket o standalone),
no adivinan objetos completos cuando el catálogo no está disponible. Queries en
infrastructure/deploy/build-intel-8082/purchase-ledger.sql. Datos incompletos
siguen fuera de la vista de builds. Validación real pendiente de la clave.

Diagnóstico corregido con prueba nativa .NET dentro de API 8082: misma clave
runtime devuelve 200 para Detail y Timeline del objetivo; 38 frames. Los 403 de
Python en host no prueban que la clave expire. Causa local de parcialidad:
eventos ITEM_PURCHASED con participantId=0. Ahora se preservan como eventos sin
jugador (SQL NULL), sin invalidar el timeline ni atribuirlos a uno de los diez.
No se requiere renovar la clave para esta recuperación. Reactivación dirigida
mediante recover-pending-timelines.py, tras validar acceso dentro del contenedor;
solo partidas incompletas ya almacenadas, sin barrer historiales Riot.

Recuperación real: corrección de participantId=0 completa diez timelines de
13. Tres descargas fallaban por presupuesto global de cuerpo de 1 MiB. Se
implementa streaming acotado a 8 MiB solo para Timeline, timeout de cuerpo y
pruebas de aceptación/rechazo del tamaño; Detail conserva 1 MiB. Se reactivan
únicamente los tres objetivos incompletos tras desplegar esta corrección.

### Evidencia final Timeline (2026-12-10)

API 8082 desplegada en de6a2be, saludable. Trece partidas reales, 130 participantes,
13 timelines completos, 12304 eventos con identidad única y 3860 frames. La
referencia del PO contiene diez participantes, 1039 eventos y 380 frames.
Cola sin pendientes; ledger 13 complete. Repetir detalle conservó 12304 eventos
y produjo duplicate_complete sin volver a descargar timeline. Vista build_order:
5572 filas, 84 compras con undo observado y 5481 eventos vinculados al catálogo.
Consultas purchase-ledger.sql ejecutadas correctamente sin volcar datos personales.
Catálogo 1726 definiciones de dos parches; datos legacy sin anotación de undo
permanecen desconocidos. 211 unitarias pasan (2 omitidas), 91 integraciones pasan
(7 omitidas), Release build aprobado. Fixtures de integración retirados después
de probar; ninguna fixture en DB activa. Se eliminó únicamente la clave vieja
del archivo tmpfs de despliegue, evitando fallback accidental; recrear API con
recreate-api.py que conserva el secreto y la imagen activos en memoria. No hay
renovación necesaria ni bloqueo de Riot observado desde el contenedor.

## Integración autorizada a main — 2026-12-10

PO autoriza push/PR/merge, sujeto a checks. Revisión desde origin/main 83a3e0f
sin conflictos; commits de captura anteriores están preservados por equivalencia.
Se incorporan migraciones 001/002 y consultas inspect.sql antes ignoradas por
la regla global *.sql; whitelist limitada evita repetir esa omisión. Migrador
serializa arranques concurrentes con advisory lock. CI utiliza PostgreSQL nuevo
exclusivo _test, prueba migraciones 001–005 y construye API/web ARM64. Captura
real sigue apagada en appsettings por defecto; flags de 8082 son opt-in del
sandbox privado. No se recrean sus contenedores ni se tocan volúmenes/datos reales.
Auditoría npm detectó vulnerabilidades transitivas: lockfile actualizado dentro
de rangos existentes, sin cambios de UI ni dependencias directas. Auditoría .NET
sin vulnerabilidades. Pruebas frontend 134, backend 211 unitarias/91 integración,
Release y formato pasan; auditoría/CI final se enlazará en PR e historia #155.

## Despliegue autorizado Champion Insights en 8082 — 2026-12-10

Revisión validada `8ef1701` de #160 desplegada en API/web de 8082, incluyendo
Tier List #159. Backup PostgreSQL verificado, cola preservada, migraciones false,
ambos servicios healthy y seis tamaños responsive aprobados. Otros contenedores
y previews sin intervención. Informe y rollback: [DEPLOY_8082.md](features/ECHO_CHAMPION_INSIGHTS_01/DEPLOY_8082.md).

## ECHO-CHAMPION-ITEMS-02 — 2026-12-11

Nueva rama apilada sobre #160: objetos separados en inicio reconstruido0–120s,
botas compradas, trinkets usados y objetos finales verificables. Misma estadística
compartida, filtros y caché. Sin Riot, DDL ni cambios de captura. Ejemplo real
Veigar MID420:70 observaciones,57 inicios y62 historiales de botas cubiertos.
Preview independiente18135/API18136 solo lectura; entornos compartidos intactos.
254 unitarias,137 integraciones,153 frontend y seis viewports aprobados.
[Contrato, SQL, decisiones y capturas](features/ECHO_CHAMPION_ITEMS_02/README.md).

## ECHO-CHAMPION-ITEMS-03

Inicio ocupa el ancho completo, con dos combinaciones en escritorio. Botas y
trinkets comparten la siguiente fila. Los objetos principales y situacionales
se presentan en grillas de tres y hasta cinco columnas, respectivamente.
Cada opción muestra frecuencia y Win Rate, con cobertura por sección.
El preview privado en 18138 usa la API de lectura existente en 18136.

## ECHO-CHAMPION-INTELLIGENCE-02 — PR 4

- Base apilada confirmada: PR #169, `f706eeb273cd686bbe9550fc570435521c5bc5dd`.
- Implementación: relaciones históricas verificables en endpoint separado `/api/v1/champions/{id}/relations`; carga diferida, caché acotada y filtro idéntico de campeón/rol/parche/cola/región. El contrato informa `availability=available|insufficient`. No lee timelines ni identidades de jugadores.
- Auditoría SQL readonly del corpus (2026-12-20): 1.398 partidas y 13.970 participantes de rol; 13.936/13.936 referencias no nulas verificables recíprocamente; Yunara ADC 96/96, Lux Support 199/200, Veigar Mid 162/162, Garen Top 101/101, Lee Sin Jungle 105/106. Las muestras de parejas están concentradas en 1–3 partidas; ver `scripts/champion-insights/audit-relations.sql`. Es una instantánea: el crawler sigue activo.
- Matchups usan rivales directos recíprocos del mismo rol y equipo contrario, con roles únicos. Sinergias usan aliados del mismo equipo con rol único. Se excluyen sintéticos, incompletos, expirados y pares ambiguos.
- Se omiten baneos sugeridos: la política oficial de Riot prohíbe apps que dicten decisiones de juego. Resultados históricos descriptivos, nunca causales.
- Tasas base Jeffreys `(W+0,5)/(N+1)`; regularización de pareja con prior Beta de intensidad `k=12` centrado en tasa esperada; media posterior `(w+k·p)/(n+k)`. Para sinergia, esperado = media de tasas Jeffreys LOO del campeón y del aliado en su rol. Umbrales configurables: mínimo 10 partidas y 3 pp relevantes. Clasificación usa regularización e intervalo, no el porcentaje bruto; sin evidencia mínima no se clasifica ni rellena.
- Wilson 95% es el intervalo observado de la pareja. La incertidumbre de la diferencia usa combinación conservadora de distancias Wilson (aproximación, no intervalo simultáneo exacto). La cantidad adicional estimada es el faltante hasta diez observaciones.
- Pruebas del algoritmo e integración PostgreSQL usan fixtures sintéticos aislados. El preview debe usar PostgreSQL readonly. PR4 no está integrado y no se despliega en 8080.
- Publicación: Draft PR #170, rama `feature/echo-champion-intelligence-02-pr4`, apilada sobre PR #169. CI completo (SQL fixtures, .NET, web, compose amd64, API/web arm64) verde en commit `e223e6a9b479ba462afdc2b07c01397a4d819702`.
- Preview privado en worker-1, web `127.0.0.1:18092`, API `127.0.0.1:18093`; acceso del PO mediante túnel SSH/Tailscale. PostgreSQL `ReadOnly=true`, migraciones y captura deshabilitadas. No tocar 8080–8083 ni otros previews.

## ECHO-CHAMPION-INTELLIGENCE-02 — PR 5 (en revisión)

- Base apilada: HEAD `a36ee522d378d023b27bd27ecd6ff9481eaae047` del PR #170.
- Endpoint separado `/api/v1/champions/{id}/insight-filters`; opciones por campeón agregadas desde partidas elegibles. No expone IDs de partida ni identidades.
- Parche, cola, región y rol actualizan URL; el parámetro `back` conserva filtros hacia Tier List y las relaciones preservan el contexto al abrir otros campeones. Se ofrece `ALL` solo donde hay posiciones; cola 450 no muestra rol, envía `UNKNOWN` y presenta estado localizado.
- Snapshot SQL readonly 2026-12-20: colas capturadas 400, 420, 440, 450 y 480. Cola 450: cinco partidas elegibles, participantes sin rol de línea. Cola 480: cinco partidas y posiciones presentes. No se habilitan otras colas sin evidencia; la instantánea puede cambiar mientras corre el crawler.
- Pruebas PostgreSQL en base aislada; corpus compartido consultado en solo lectura. Sin cambios al crawler, intervalo, checkpoint, cola durable ni esquema.
- Validación: 194 frontend; 291 .NET unitarias y 156 integración (opt-in ajenas omitidas); la integración PostgreSQL omitida de #170 y los tests de filtros pasan 25/25 sin omisiones. Lint, build, type-check, formato de archivos tocados y `dotnet format` pasan.
- Chromium: 24 combinaciones de 8 viewports × ES/EN/PT-BR sin overflow; ARAM 450 real de Yunara sin selector de rol. Capturas `desktop-es-1440.png`, `mobile-es-390.png` y `aram-roleless-es-390.png` en `/data/projects/echo-champion-intelligence-pr5-preview/captures`.
- Preview privado en `127.0.0.1:18097` (API `127.0.0.1:18098`), PostgreSQL readonly, capture/migrations deshabilitados. PR5 sigue sin merge; no se desplegó en 8080. El `npm run format:check` global señala nueve archivos previos no relacionados; el formato de todos los archivos frontend tocados pasa.
- Publicación: Draft PR #171, rama `feature/echo-champion-intelligence-02-pr5`, base `feature/echo-champion-intelligence-02-pr4`; commit de implementación `c6aed2cafb0e7ce16177c5ab892d37bf18da2c8e`. CI de web, .NET, contenedores amd64 y arm64 pasó.

## Champion Tier List compacto — 2026-12-20

- Base de trabajo: revisión desplegada en 8080 y HEAD `32ef5b3d48ad8c305e84d1bbd992ba5764522a80` del PR #171; rama apilada independiente `feature/echo-champion-tier-list-01`.
- Wilson: filtro de aplicación `WilsonLower95 >= 25d` (límite inclusivo sin redondeo), antes de serializar la lista. Resumen distingue filas totales, visibles, filas bajo corte y partidas de contexto. La bandera `includeZeroWins` se acepta por compatibilidad pero no altera el corte.
- Presentación: tabla compacta ordenable por defecto y grilla por tier. Filtros, presentación y orden se reflejan en URL; los enlaces a Champion Insights conservan el retorno con filtros, vista y orden.
- Disponibilidad de rol: el mismo query context devuelve `availableRoles` desde las observaciones existentes. Si no hay roles de línea, no se muestran botones de rol. No se inventan roles para ARAM ni para colas no verificadas.
- Colas del corpus al auditar: 400 (287), 420 (851), 440 (309), 450 (31), 480 (31), 710 (1). El catálogo de Riot verifica 480 Swiftplay y no contiene 710. El registro único 710 es `CLASSIC`/mapa 11/parche 16.22; no basta para etiquetarlo y se conserva el fallback localizado por ID.
- Validación SQL independiente del contexto API previo de 8080 (16.24/420/la1): 445 entradas, 701 partidas; 169 entradas Wilson ≥25 y 276 <25. No se modifica el conteo de partidas.
- La comparación de parche previo queda pendiente, sin métrica en UI, hasta demostrar contextos comparables.
- PR #172 Draft apilado sobre #171; HEAD de implementación `5f2a8b9`. Desplegado por solicitud del PO en 8080 únicamente: `statistics-api` (`echo-8080-api:tier-list-4f72905`) y `web` (`echo-8080-web:tier-list-aeef6de`). La API principal, stats-router, crawler, PostgreSQL, 8081–8083 y previews existentes permanecieron intactos. Readiness HTTP 200 y contenedor de estadísticas configurado `ReadOnly=true`, `ApplyMigrationsOnStartup=false`.
- Preview web privado local: `127.0.0.1:18100`, conectado al stats-router/endpoint readonly existente. Chromium verificó las 8 resoluciones × 3 idiomas × tabla/grilla (48 combinaciones) sin overflow de página. Capturas desktop/móvil antes y después en `/data/projects/echo-champion-tier-list-captures/{before,after}`.
- Snapshot real visto tras despliegue (crawler activo, 2026-12-21): API y consulta SQL independiente `BEGIN READ ONLY` coinciden en 449 entradas, 171 visibles, 278 bajo Wilson y 707 partidas de contexto. El mínimo Wilson visible sin redondear es 25.045836452765716 %. Los conteos son dinámicos; el snapshot anterior queda registrado arriba.
- Validaciones de código: .NET Release build y 295 unitarias; 25 integraciones relevantes; frontend lint/type-check/build y 196 pruebas; Prettier dirigido y `git diff --check`. CI web/.NET y contenedores amd64/arm64 verde en `5f2a8b9`. El `format:check` global señala nueve archivos preexistentes ajenos a este cambio; los archivos modificados de código pasan verificación dirigida.
