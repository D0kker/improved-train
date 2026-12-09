# F4C — validación de IAM v5

Fecha: 2026-12-09. Cuenta `549509005555`, región `us-east-1`, stack Identity Center `improved-train-identity-center`. La plantilla completa se generó desde el baseline `identity-center-baseline.yaml` suministrado por el PO; el baseline original se mantuvo en `/tmp` y no se añadió al repositorio.

## Artefactos y resultado

La plantilla desplegable es [`improved-train-permission-sets-v5.yaml`](../improved-train-permission-sets-v5.yaml); su diff es [`improved-train-permission-sets-v4-v5.diff`](../improved-train-permission-sets-v4-v5.diff). Se regenera con [`prepare-f4c2-identity-template.py`](../scripts/prepare-f4c2-identity-template.py).

El generador verificó contra el baseline: ocho statements del Provisioner idénticos a los ocho empaquetados, Sids únicos, cuatro recursos originales, secciones Parameters/Outputs, DataTester Permission Set, asignaciones y logical IDs preservados. Resultado CFN esperado: Modify de `ProvisionerPermissionSet` y Add de `F4CRuntimeIdentityExecutionRole`; no se reemplazan ni eliminan asignaciones.

- `aws cloudformation validate-template` en cuenta/región objetivo: aceptado; declara `CAPABILITY_NAMED_IAM`.
- `cfn-lint 1.62.0` en contenedor Python fijado para v5 y la plantilla runtime: exit 0, sin hallazgos.
- YAML parseable por el generador con soporte para tags intrínsecos CloudFormation; no usa aliases.
- Presupuesto IAM: Provisioner 9,414 bytes sin espacios / límite 10,240 y 9,414 bytes totales / límite 32,768; rol de ejecución 5,510 bytes sin espacios / límite 10,240.
- Comparación semántica estructural: pasa las aserciones del generador y preserva los recursos protegidos.
- No se creó ni ejecutó Change Set. No se modificaron permisos de la sesión actual.
- `access-analyzer:ValidatePolicy`, `iam:SimulateCustomPolicy` y simulación efectiva contra AWS no pudieron ejecutarse con la sesión actual. El error AccessDenied de ValidatePolicy fue observado. V5 incluye los permisos de validación/simulación de políticas candidatas para después de su aplicación; habrá que correrlos con la autorización disponible.

## Alcance del delta

19 statements nuevos del Provisioner permiten crear/revisar/ejecutar Change Sets con nombres reservados, pasar solo el rol de ejecución dedicado al servicio CloudFormation, recuperar el stack runtime, inspeccionar roles y validar/simular políticas. Trust Anchor/Profile/CRL quedan bajo tags exactos, región y tipos de recurso del proyecto según admite cada operación. Se añade un rol CloudFormation dedicado cuyo trust requiere SourceAccount y SourceArn del stack runtime.

El rol CFN puede crear solo el rol runtime con nombre y tags previstos, consultar/borrar ese rol en rollback, asociar/desasociar solo la política `improved-train-builds-runtime-dev`, y pasar dicho rol solo a `rolesanywhere.amazonaws.com`. No concede cambios posteriores a trust policies ni edición de documentos de políticas. El Provisioner no recibe administración de Identity Center, `AdministratorAccess`, acceso IAM general ni permisos de modificar DynamoDB y límites.

### Riesgos residuales revisados

- `iam:CreateRole` acepta el documento trust del template. IAM no tiene condición de contenido para filtrar el `AssumeRolePolicyDocument`; por ello el nombre, tags, ARN y `ResourceTypes` del Change Set se restringen, no se concede `UpdateAssumeRolePolicy` y cada Change Set debe revisarse con `--include-property-values` antes de ejecutarse. Comprobar explícitamente principal Roles Anywhere y condiciones de Trust Anchor/cuenta/CN/SAN.
- `iam:PassRole` se limita al ARN exacto y servicio de destino; Attach/Detach exige `iam:PolicyARN` exacta. El rol CFN está reservado al stack de runtime.
- IAM no modela el ARN del Trust Anchor en `rolesanywhere:ImportCrl`; la referencia de autorización muestra la acción sin recurso y con tags de solicitud. Solo se puede fijar región y tags del proyecto, y luego manejar el CRL por ARN/tag. Por esto no etiquetar CRL ajenos al workload con esos tags.
- El `ResourceTypes` de CloudFormation restringe los tipos aceptados, pero no prueba por sí solo que cada uno sea necesario ni verifica el contenido semántico del template. Revisar el Change Set completo antes de ejecutar.

La plantilla runtime existente no se modificó. La política runtime conserva la tabla/GSI ya existentes y el periodo de sesión de 900 segundos. El estado final del Trust Anchor y Profile debe ser deshabilitado tras las pruebas; ingesta real y #114 permanecen bloqueados.

## Despliegue administrativo requerido (no ejecutado)

Un administrador con autorización existente debe crear en consola un Change Set UPDATE para `improved-train-identity-center`, seleccionar el archivo v5 y mantener los valores actuales de parámetros. Declarar `CAPABILITY_NAMED_IAM`. Revisar que la única diferencia de recursos sea Modify de `ProvisionerPermissionSet` y Add de `F4CRuntimeIdentityExecutionRole`; la política Permission Set conserva el baseline más el delta. Rechazar cualquier cambio en DataTester, asignaciones, parámetros u outputs. Después de aprobación y ejecución por el administrador, renovar SSO, revisar el rol/policy dedicados y simular permisos. Codex no ejecutó la actualización ni creó el Change Set.
