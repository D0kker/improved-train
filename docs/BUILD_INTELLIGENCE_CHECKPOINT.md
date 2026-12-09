# Checkpoint local previo a F4B

El PO autorizó exclusivamente commits locales en `feature/build-intel-dynamodb`,
base `6b452208a3aa`. Las descripciones anteriores de fases sin commits conservan
su carácter histórico; esta autorización no inicia F4B ni habilita AWS/Riot.

## Respaldo y preservación

Antes de staging se respaldaron los 35 archivos modificados/no rastreados
relevantes mediante tar, parche tracked y manifiesto SHA-256 en
`/tmp/build-intel-checkpoint-backup.s07C1s` (permisos de creación 0700/0600).
Archivo: `accumulated.tar.gz`.
SHA-256: `43c3fa8c27cd38109b40debe9cd64fc1140bb00b2b5a6675b2cad14a6e16dc02`.
Se excluyeron archivos ignorados, binarios de build y credenciales. La búsqueda
de patrones de claves AWS/Riot y claves privadas no encontró coincidencias.
La comprobación del manifiesto pasó para los 35 archivos antes de las adiciones
documentales de este checkpoint; el código acumulado no se modificó.

La copia de validación `/tmp/build-intel-checkpoint-validation.HHewD4` se genera
con `git checkout-index` después de cada staging. Solo contiene los archivos
versionados en ese checkpoint, sin los archivos posteriores del working tree.
No se modifica el worktree Echo UI ni se cambian ramas ajenas.
La comparación de su estado y hashes detectó actividad concurrente en frontend
y documentación durante la validación; no se afirma que dicho worktree haya
permanecido estático. Este agente solo realizó lecturas allí.

## Commits y validación independiente

| Checkpoint | SHA | Validación |
|---|---|---|
| Modelos Match-V5 y timeline | `ff6642b` | Release sin warnings; 131 unitarias y 35 integraciones, 2/1 skips opt-in |
| Persistencia, TTL y sizing | `cd4d68d` | Release; 6 pruebas focalizadas; 1 DynamoDB Local oficial |
| Estadísticas | `60fab51` | Release; 7 pruebas de normalización/timeline/estadística/repositorio |
| API histórica | `52744ba` | Release; 4 pruebas HTTP/caché/flags/OpenAPI |
| Documentación e infraestructura | este commit | Release y suite completa; cfn-lint, Compose y diff-check |

La copia aislada del quinto checkpoint y la validación final del worktree pasan
138 unitarias y 45 integraciones (2 skips opt-in por suite); DynamoDB Local
oficial pasa por separado. cfn-lint 1.62.0 valida la plantilla en contenedor
temporal. Compose principal/local y diff-check pasan. Logs locales conservados
en el directorio de respaldo (checkpoint1.log a checkpoint5.log, final.log y
cfn-lint.log).

Todos los commits son acumulativos sobre el anterior. Los tests compartidos
BuildIntelligenceTests van con estadísticas porque referencian también el motor
estadístico y el repositorio. Las pruebas de ResourceMemoryTests se conservan en
el último checkpoint junto con su investigación documentada; es el único cambio
de test preexistente de F4A.1 y no altera funcionalidad.

Archivos por grupo:

1. BuildModels, MatchBuildNormalizer, TimelinePurchaseProcessor, RiotMatchData,
   RiotApiClient.
2. Directory.Packages.props, csproj Infrastructure, IBuildSnapshotRepository,
   DynamoDbBuildRepository, DynamoDbSizeEstimate, BuildIntelligenceIntegrationTests,
   BuildRetentionTests, DynamoDbLocalIntegrationTests, Compose local y script.
3. BuildStatistics y BuildIntelligenceTests.
4. BuildApiOptions, HistoricalBuildContracts, HistoricalBuildQueryService,
   HistoricalBuildDataSources, HistoricalBuildEndpointMapping, Program,
   appsettings.json, appsettings.Development.json y HistoricalBuildApiTests.
5. Documentos BUILD_INTELLIGENCE_*, PROJECT_CONTEXT, DECISIONS, TODO, plantilla
   CloudFormation y ResourceMemoryTests.

Para obtener el inventario exacto: `git show --format=fuller --stat <SHA>` y
`git diff --name-status 6b452208a3aa..HEAD`.

## Estabilidad y límites

ResourceMemoryTests fue previamente intermitente. F4A.1 aisló la pila de análisis
y mantuvo las aserciones; doce repeticiones pasaron. La posible retención por una
continuación async sigue siendo una hipótesis, sin causa definitiva demostrada.
No se desactivó la prueba ni se amplió el número de rondas de GC.

El esquema, los valores de flags y las limitaciones existentes permanecen.
La suite ordinaria omite benchmarks opt-in y DynamoDB Local; la prueba local
oficial se ejecuta por separado. DynamoDB Local no certifica IAM, throttling,
capacidad, precio ni consistencia de AWS real.

## Inicio futuro de F4B

1. Revisar estos cinco commits y autorizar explícitamente el alcance de F4B.
2. PO confirma cuenta personal esperada, región, presupuesto y rol/perfil
   `improved-train-personal`; prepara personalmente credenciales temporales.
3. Autorizar por separado una comprobación STS y cotejar identidad antes de
   considerar ChangeSets o aprovisionamiento.
4. Revisar TTL, costos, Retain y limpieza según AWS_PREPARATION; ejecutar solo
   los pasos específicamente autorizados.
5. #114 sigue bloqueando datos Riot reales y exposición pública. Ingesta,
   backfill y API histórica siguen apagados; recomendaciones activas prohibidas.

Este checkpoint no incluye push, merge, rebase, Kanban, despliegue ni recursos AWS.
