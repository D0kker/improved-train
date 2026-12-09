# BUILD-INTEL — preparación AWS 4A

## F4B.2 Retry — corrección IAM y ChangeSet (2026-12-09 UTC)

Esta actualización sustituye el estado histórico de ausencia de llamadas AWS
del texto inferior. No se ejecutó el ChangeSet ni se aprovisionó DynamoDB/IAM.
HEAD 4ce073eed8eec39e489c7e101e24081f79bd8941; corrección local sin commit.
Perfil explícito improved-train-personal, us-east-1; STS confirmó cuenta
5495••••5555 y rol SSO ImprovedTrain-Provisioner. Se excluyeron credenciales
ambientales estáticas y fallback metadata; no se usaron otros perfiles.

Corrección: CreateTable queda limitado al ARN construido con AWS::Partition,
AWS::Region, AWS::AccountId, ProjectName y Environment, sin Resource wildcard.
Se reemplaza dynamodb:TableName por aws:RequestTag/Project=improved-train y
aws:RequestTag/Environment (coinciden con tags existentes). No se cambia el
tag Project hardcoded ni el esquema. Runtime separa PutItem/DescribeTable
(tabla) de Query (tabla e índice exacto). Provisioning incorpora lectura y
actualización TTL/PITR y ListTagsOfResource/UntagResource para mantenimiento.

Validación semántica contra la referencia oficial: las acciones de gestión,
PutItem y DescribeTable usan tabla; Query admite tabla/índice; CreateTable
admite ARN de tabla y RequestTag. Condiciones solo en CreateTable, no en
lecturas que no llevan tags en la petición. Ambas políticas dependen de tabla
mediante GetAtt; no existe dependencia inversa ni ciclo. Crear las políticas
no las adjunta a un principal ni concede permisos al rol SSO que ejecuta CFN.

cfn-lint 1.62.0 en python:3.12-slim temporal (mount readonly) PASS;
ValidateTemplate PASS con CAPABILITY_NAMED_IAM. git diff --check PASS.
DescribeStacks y DescribeTable confirmaron ausencia previa (ValidationError
stack inexistente y ResourceNotFoundException, respectivamente), no AccessDenied.

ChangeSet CREATE creado, sin ejecución:

```text
arn:aws:cloudformation:us-east-1:549509005555:changeSet/build-intel-dev-initial-001/13e47985-2804-44cb-898f-f41edb99f9c2
```

Stack improved-train-build-intel-dev. Fecha 2026-12-09T02:51:55Z.
Status CREATE_COMPLETE; ExecutionStatus AVAILABLE; StatusReason null.
Solo Add: BuildTable (AWS::DynamoDB::Table), BuildRuntimePolicy y
BuildProvisioningPolicy (AWS::IAM::ManagedPolicy). Sin Modify/Remove ni extras.
Crear el ChangeSet CREATE puede dejar el contenedor de stack en REVIEW_IN_PROGRESS;
no equivale a desplegar sus recursos.

Parámetros efectivos: ProjectName=improved-train, Environment=dev,
EnablePointInTimeRecovery=false, TableMaxWriteRequestUnits=10,
TableMaxReadRequestUnits=20, IndexMaxWriteRequestUnits=10,
IndexMaxReadRequestUnits=20. Capability CAPABILITY_NAMED_IAM.

Permisos comprobados mediante éxito de operaciones: sts:GetCallerIdentity,
cloudformation:ValidateTemplate/CreateChangeSet/DescribeChangeSet,
cloudformation:DescribeStacks y dynamodb:DescribeTable (respuesta de ausencia).
No se simuló ni certificó el conjunto de permisos de ejecución futura.

Antes de F4B.3 revisar cloudformation:ExecuteChangeSet y los permisos efectivos
de ejecución. DynamoDB: CreateTable, DescribeTable, UpdateTable,
DescribeTimeToLive/UpdateTimeToLive, DescribeContinuousBackups/
UpdateContinuousBackups, TagResource/UntagResource/ListTagsOfResource sobre
tabla exacta. IAM sobre las dos políticas nombradas: CreatePolicy, GetPolicy,
GetPolicyVersion, ListPolicyVersions, CreatePolicyVersion,
SetDefaultPolicyVersion, DeletePolicyVersion, DeletePolicy y, si CFN necesita
consultar adjuntos al eliminar, ListEntitiesForPolicy. No se requieren adjuntos
por esta plantilla. Estas son necesidades a revisar, no permisos otorgados.
Si se usa un rol CFN futuro, requerirá diseño independiente, trust policy e
iam:PassRole específico; no se creó ni se amplió Permission Set.

Riesgos: nombres IAM globales por cuenta pueden colisionar entre regiones;
ChangeSet disponible no garantiza éxito de ejecución ni permisos completos.
Retain conserva tabla al borrar/reemplazar; no es rollback de datos. Límites
de throughput y TTL no garantizan techo monetario de $5. No activar consumidores.
Rollback antes de ejecutar: cancelar/eliminar únicamente este ChangeSet tras
autorización; no se hizo. Después de ejecutar, revisar recursos retenidos y
consumidores antes de cualquier limpieza; no agregar DeleteTable a runtime.

Propuesta de commit local, NO realizado:
fix(build-intel): scope DynamoDB provisioning IAM and validate dev change set

#114 sigue bloqueando activación. Flags de DynamoDB/API histórica, ingesta y
backfill no se modificaron. No hubo Riot, frontend, backend funcional, Kanban,
commit, push, merge, rebase ni cambios de permisos externos.

Referencias:
https://docs.aws.amazon.com/service-authorization/latest/reference/list_dynamodb.html
https://docs.aws.amazon.com/AWSCloudFormation/latest/TemplateReference/aws-resource-iam-managedpolicy.html

Estado: propuesta local para revisión del PO. No se usó AWS CLI, no se verificó
STS y no se creó ningún stack, ChangeSet, tabla, rol, presupuesto o alarma.

## Parámetros candidatos de dev

| Parámetro | Candidato | Estado |
|---|---|---|
| Región | `us-east-1` | pendiente de aprobación |
| Stack | `improved-train-build-intel-dev` | pendiente de aprobación |
| Tabla | `improved-train-builds-dev` | plantilla preparada |
| Capacidad | `PAY_PER_REQUEST` | preparada |
| Cifrado | SSE administrado por DynamoDB | preparado |
| PITR | desactivado inicialmente en dev | parámetro CFN |
| Retención sintética | 30 días mediante `expiresAt`/TTL | requiere completar escritura antes de activar |
| Presupuesto | `$5 USD/mes` como alerta candidata | no creado |

La plantilla usa `ProjectName=improved-train` y `Environment=dev`. Los recursos
de la tabla tienen tags `Project`, `Environment`, `ManagedBy` y `DataClass`.
`DeletionPolicy` y `UpdateReplacePolicy` permanecen en `Retain` como protección;
eso significa que borrar el stack no borra la tabla ni detiene su facturación.
El procedimiento de limpieza debe identificar y borrar la tabla manualmente,
después de exportar/retener los datos aprobados y de confirmar que no hay
consumidores.

## Herramientas y autenticación

En este host:

- AWS CLI: no instalado; no se intentó instalarlo globalmente.
- Docker: 29.1.3 cliente/servidor.
- SDK .NET: `AWSSDK.DynamoDBv2 4.1.0.4`.
- `~/.aws/config` y `~/.aws/credentials`: ausentes.
- Variables `AWS_*`/`AMAZON_*`: ausentes.

Instrucciones para el PO, fuera de este worktree:

1. Instalar AWS CLI v2 desde el instalador oficial.
2. Crear o recibir una identidad personal con permisos mínimos y MFA; no usar
   la cuenta corporativa ni el perfil `default`.
3. Configurar el perfil dedicado `improved-train-personal` mediante SSO o un
   mecanismo de credenciales temporales. No compartir access keys o secret keys
   por chat ni guardarlas en Git.
4. Fijar explícitamente región y perfil en cada comando:

```bash
export AWS_PROFILE=improved-train-personal
export AWS_REGION=us-east-1
aws configure list --profile improved-train-personal
aws sts get-caller-identity --profile improved-train-personal
```

La identidad y la cuenta deben compararse con la cuenta personal esperada antes
de cualquier operación. El agente no ejecutará esos comandos autenticados sin
confirmación explícita del PO. AWS CLI admite perfiles que asumen un rol y
credenciales temporales; la caché local no debe copiarse al repositorio.

## Costos: medición local y modelo de estimación

El emulador local valida operaciones, pero no mide facturación AWS. Las
fixtures actuales validan 3 escrituras para una partida sintética de dos
participantes sin eventos y la prueba oficial valida el esquema; el repositorio
rechaza elementos por encima de 350 KiB, con límite físico de 400 KiB. No hay aún
telemetría de bytes agregada en producción, por lo que los siguientes números
son un modelo de planificación, no consumo medido en AWS.

Para una partida completa con diez participantes y elementos de hasta 1 KiB:

```text
escrituras base = 1 metadata + 10 participantes + E eventos = 11 + E
amplificación GSI = 10 participantes indexados
WRU aproximadas = 21 + E
```

Los elementos mayores de 1 KiB consumen varias WRU. Una consulta eventual de
hasta diez elementos de menos de 4 KiB consume aproximadamente 5 RRU; un hit de
caché consume 0 RRU. El GSI es `ProjectionType: ALL`, por lo que su tamaño debe
contarse también en almacenamiento y amplificación.

Escenario de planificación: `E=100`, una consulta no cacheada por partida y
64 KiB promedio total por partida incluyendo índice. Las cifras de capacidad no
incluyen retries ni picos:

| Partidas/mes | WRU/mes | RRU/mes | Datos añadidos aprox. | Storage tras TTL de 30 días* |
|---:|---:|---:|---:|---:|
| 1.000 | 121.000 | 5.000 | 0,06 GiB | 0,06 GiB |
| 10.000 | 1.210.000 | 50.000 | 0,61 GiB | 0,61 GiB |
| 100.000 | 12.100.000 | 500.000 | 6,10 GiB | 6,10 GiB |
| 1.000.000 | 121.000.000 | 5.000.000 | 61,04 GiB | 61,04 GiB |

\* TTL es una propuesta aún no conectada; sin TTL el almacenamiento es
acumulativo. Como referencia de planificación, AWS factura WRU por incrementos
de 1 KiB, RRU eventual por incrementos de 4 KiB y almacenamiento por bytes más
overhead. La página oficial consultada muestra `$0.625 por millón de WRU`,
`$0.125 por millón de RRU` y `$0.25/GB-mes` después de los primeros 25 GB del
Free Tier para tablas Standard en su ejemplo de us-east-1. Son precios sujetos a
cambio y no constituyen una cotización.

Con esas referencias, el escenario de 1.000.000 partidas sería aproximadamente
`$75.63` de WRU, `$0.63` de RRU y unos `$9` de almacenamiento por encima de
25 GiB, antes de PITR, transferencia, impuestos, reintentos y otros servicios.
El presupuesto candidato de `$5/mes` solo es plausible para volúmenes pequeños
o una retención mucho menor; no debe aprobarse para el escenario de un millón.

## Seguridad y guardas

- `BuildIntelligence:DynamoDb:Enabled=false` y API histórica deshabilitada por
  defecto.
- Ingesta real, backfill y proveedor real de parches deshabilitados.
- #114 sigue bloqueando datos Riot reales y exposición pública.
- El runtime solo necesitaría `PutItem`, `Query` y `DescribeTable` sobre la tabla
  e índice; provisioning queda separado.
- No se registran credenciales, tokens, PUUIDs ni respuestas completas.
- Límites de API, paginación, concurrencia, timeout y caché se mantienen locales.
- Antes de desplegar se deben crear alarmas de presupuesto y métricas de errores,
  throttling, latencia, tamaño y consumo; no se crean en esta fase.

## Plan de aprovisionamiento futuro

1. PO confirma cuenta personal, región, presupuesto, retención y #114.
2. Ejecutar `cfn-lint` y revisar el diff de CloudFormation.
3. Con el perfil dedicado, ejecutar únicamente `sts get-caller-identity` y
   confirmar cuenta/ARN/región.
4. Ejecutar `aws cloudformation create-change-set` para
   `improved-train-build-intel-dev`, sin `--execute-change-set`.
5. Revisar PK/SK, GSI, IAM, tags, PITR, Retain, costos y cambios del ChangeSet.
6. Tras aprobación explícita, ejecutar el ChangeSet y obtener outputs.
7. Probar solo fixtures sintéticas, IAM runtime, escrituras condicionales,
   actualización de incompletos, Query paginada y límites de tamaño.
8. Medir WRU/RRU, latencia, almacenamiento, retries y caché con CloudWatch.
9. Si falla: detener consumidores, desactivar flags, conservar la tabla para
   diagnóstico y revertir la aplicación a la configuración deshabilitada.
10. Para limpiar: exportar lo aprobado, verificar dependencias, eliminar TTL o
    datos según la política, borrar tabla y confirmar ausencia de recursos
    Retain facturables. No usar `delete-stack` como sustituto de esa revisión.

No se debe habilitar ingesta, backfill, recomendaciones ni API pública como
parte de este procedimiento.
