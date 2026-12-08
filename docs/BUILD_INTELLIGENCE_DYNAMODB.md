# Champion Build Intelligence: modelo inicial

Estado: diseño e implementación local, sin aprovisionamiento AWS ni ingesta real.

## Guardas de cumplimiento

El producto se limita a partidas finalizadas y análisis histórico. No se consulta
ni persiste información de una partida activa para dar ventaja competitiva, no se
intenta identificar jugadores ocultos y no se presentan asociaciones como hechos.
La revisión de #114 sigue requiriendo registrar/auditar el producto y mantener el
boilerplate visible de Riot antes de una publicación. La API key continúa siendo
secreto de runtime de API/worker. Estas guardas se basan en las políticas oficiales
consultadas el 2026-12-08 y deben revisarse ante cambios de Riot.

## Tabla e índices

Una tabla `improved-train-builds-{environment}` usa `pk`/`sk` y el GSI
`by-build-dimension`:

| Registro | PK | SK | GSI1PK/GSI1SK |
|---|---|---|---|
| partida | `MATCH#{region}#{matchId}` | `META#build-v1` | — |
| participante | misma PK | `PARTICIPANT#{puuid}#build-v1` | `BUILD#{patch}#{champion}#{role}#{queue}` / `epoch#{matchId}#{puuid}` |
| timeline | misma PK | `TIMELINE#{timestamp}#{participant}#{event}#{item}` | — |

El GSI permite consultar por campeón/parche/rol/cola y ordenar por fecha sin
`Scan`. La ausencia de `patch` no entra al índice, y no se mezclan parches por
defecto. `gameVersion` conserva la versión exacta; `patch` es `major.minor` y
`dataVersion` conserva la versión de Data Dragon/iconos usada por el catálogo.
El esquema se etiqueta con `build-v1` para permitir migraciones explícitas.

Los `PutItem` llevan una condición que acepta claves nuevas o registros marcados
incompletos; una clave completa vuelve a ser idempotente para
`matchId + puuid + schemaVersion`. Los datos ausentes son `NULL` o una colección
ausente, nunca valores inventados. El repositorio está apagado
por defecto mediante `BuildIntelligence:DynamoDb:Enabled=false`.

## Coste, retención e IAM

Se propone `PAY_PER_REQUEST` en desarrollo para evitar capacidad ociosa y
`SSE` administrado por DynamoDB. PITR queda parametrizado y apagado por defecto
hasta aprobar costo y retención. Producción requiere una decisión explícita de
retención, borrado por solicitud de privacidad, backup/rollback, alertas de
Budget y un rol de runtime con solo `PutItem`, `Query` y `DescribeTable` sobre esta
tabla; el rol de provisioning es separado. No se incluyen credenciales
ni ARNs en el repositorio.

## Riesgos operativos y consumo

Como estimación de diseño, una partida con diez participantes, un registro de
partida, diez participantes y `E` eventos de timeline produce `11 + E` escrituras
condicionales; cada reintento consume otra unidad de escritura. Las consultas del
GSI se pagan y se ejecutan por páginas. `PAY_PER_REQUEST` evita capacidad ociosa
en desarrollo, pero no elimina costo: se deben medir bytes, latencia y reintentos
con fixtures antes de fijar un presupuesto.

La clave del GSI distribuye por dimensión; una dimensión muy popular puede crear
una partición caliente. La solución posterior debe evaluar bucketing temporal o
agregados materializados si una sola combinación parche/campeón/rol/cola recibe
demasiadas escrituras. El GSI es eventualmente consistente: la API futura debe
mostrar frescura y tolerar que una consulta inmediatamente posterior a una
escritura todavía no vea el registro.

La estrategia actual actualiza un registro solo si no existe o estaba marcado
incompleto; una escritura completa no puede ser reemplazada por otra parcial.
Los fallos no transitorios se devuelven como resultado parcial sin registrar
PUUIDs; el reintento de negocio deberá repetir únicamente los registros fallidos.

## Plan AWS posterior

1. Confirmar cuenta personal, región, límite de gasto y política #114.
2. Revisar `docker compose config`, `cfn-lint` y permisos desde un perfil SSO o
   identidad de workload; nunca desde una credencial corporativa embebida.
3. Crear primero un stack `dev` con cambios revisados y fixtures sintéticos.
4. Medir WCU/RCU, latencia, almacenamiento, PITR y consultas del GSI; activar la
   feature flag solo tras validación y autorización separada.
5. Mantener la ingesta real, backfill y recomendaciones fuera de esta fase.

La preparación AWS 4A queda detallada en
[`docs/BUILD_INTELLIGENCE_AWS_PREPARATION.md`](BUILD_INTELLIGENCE_AWS_PREPARATION.md),
incluyendo nombres de dev, perfil dedicado, cálculo de WRU/RRU, presupuesto
candidato de $5 y limpieza de recursos `Retain`.

La conexión futura a la cuenta personal requiere que el PO confirme cuenta,
región y límite de gasto, ejecute `cfn-lint`/change set con un perfil personal o
rol de workload, revise IAM y CloudTrail, y cree primero un stack `dev`. Después
se validarán `PutItem`, actualización de parciales y `Query` paginada con datos
sintéticos. Solo una aprobación separada podrá habilitar la feature flag; #114
seguirá bloqueando ingesta y exposición pública.
