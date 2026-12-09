# F4C.2 — evidencia de permisos y revisión administrativa

Fecha de revisión: 2026-12-09. Alcance: cuenta personal 549509005555,
us-east-1. No se crearon ni modificaron recursos AWS en esta sesión.

## Preflight observado

La plantilla `infrastructure/aws/build-intelligence-roles-anywhere.yaml` pasó
`cloudformation validate-template` con `CAPABILITY_NAMED_IAM` en una sesión
anterior de esta misma tarea. Ese resultado valida la aceptación sintáctica de
CloudFormation; no acredita autorización para operar ni estado de recursos.

En la sesión actual, tanto STS como IAM Policy Simulator devolvieron que el
token SSO de `improved-train-personal` expiró y no pudo renovarse. Por tanto no
se pudo revalidar identidad, simular acciones, inspeccionar límites/SCP, obtener
el estado del stack, ni comprobar el documento desplegado de Identity Center.
Una consulta anterior de esta tarea a `DescribeStacks` fue denegada. El archivo
JSON candidato registra explícitamente `UNVERIFIED_ACCESS_DENIED` para el
baseline del Permission Set y el rol de ejecución. No completar esos campos por
inferencia.

Una versión previamente observada de
`improved-train-builds-runtime-dev` tenía `AttachmentCount=0` y documento
predeterminado que concede exclusivamente `DescribeTable` y `PutItem` en
`improved-train-builds-dev`, y `Query` sobre esa tabla y `by-build-dimension`.
Es evidencia histórica de esta tarea, no lectura actual. Confirmar versión y
adjunto antes de crear el Change Set.

## Candidato para revisión del administrador

`infrastructure/aws/build-intelligence-f4c2-permission-set.candidate.json` es
un paquete de revisión JSON, no un template completo ni desplegable de
CloudFormation Identity Center. Contiene los nombres y parámetros reservados
de Change Set, la propuesta incremental de inline policy para
`ImprovedTrain-Provisioner`, y candidatos de rol de ejecución. El template v2
realmente desplegado no está disponible/verificado en este checkout; no
reconstruirlo a partir del conteo/hash de statements. El administrador debe
obtener el template versionado y desplegado de Identity Center, integrar solo
el delta, preservar todas las asignaciones y Permission Sets y verificar el
diff completo antes de aplicarlo.

La propuesta de rol de ejecución permite operaciones de aprovisionamiento y
rollback limitadas a los nombres de rol y política runtime previstos y a los
recursos Roles Anywhere etiquetados del proyecto. Se quitó
`iam:UpdateAssumeRolePolicy`: no es necesario en el ciclo propuesto, porque el
trust inicial se establece en `CreateRole` y los UPDATE del stack solo cambian
`Enabled`. Se conserva `iam:DeleteRole` para rollback de recursos nuevos.
Las acciones de creación Roles Anywhere requieren `Resource: "*"` según la
referencia de autorización; se limitan por región y tags de solicitud. Las
operaciones sobre recursos existentes usan ARN de tipo, cuenta/región y tags.
Validar con Access Analyzer y simulación del rol de ejecución antes de usarlo.
La trust policy candidata del rol de ejecución limita CloudFormation mediante
`aws:SourceAccount` y el ARN de este stack. Confirmar en el primer Change Set
que la llamada de CloudFormation aporta ese `SourceArn` y puede asumir el rol.

La política del Provisioner propuesta conserva el baseline identificado por
hash/count en el paquete y agrega acciones sobre el stack exacto, permiso
`PassRole` únicamente para el rol de CloudFormation dedicado y las lecturas
Roles Anywhere necesarias. El baseline no pudo contrastarse con Identity Center
ni con la política inline actual por expiración SSO. En consecuencia, NO aplicar
el paquete hasta que el administrador confirme el baseline real y audite cada
statement. En particular, confirmar que `CreateChangeSet` condicionado por
nombre y RoleArn no permita ejecutar una plantilla diferente a la candidata;
IAM no valida por sí solo la semántica del contenido del template.

Referencias de autorización: [IAM Roles Anywhere](https://docs.aws.amazon.com/service-authorization/latest/reference/list_rolesanywhere.html), [IAM](https://docs.aws.amazon.com/service-authorization/latest/reference/list_iam.html), [CloudFormation](https://docs.aws.amazon.com/service-authorization/latest/reference/list_cloudformation.html), [roles de servicio de CloudFormation](https://docs.aws.amazon.com/AWSCloudFormation/latest/UserGuide/using-iam-servicerole.html).

## Matriz de validación

| Identidad/operación | Acciones previstas | Resultado verificable en esta sesión |
| --- | --- | --- |
| Provisioner — validar plantilla | `cloudformation:ValidateTemplate` | Validación estructural previa aprobada; permiso IAM actual no re-simulado |
| Provisioner — Create/Describe/Execute/Delete Change Set y lecturas del stack | Acciones CloudFormation acotadas al stack runtime | No verificable; SSO expirado; no se creó Change Set |
| Provisioner — pasar el rol de ejecución | `iam:PassRole` al ARN exacto, condicionado a CloudFormation | No verificable |
| Rol CloudFormation — IAM runtime | Crear rol etiquetado, leer/asociar la política existente, borrar en rollback | Candidato local; permiso efectivo no simulado |
| Rol CloudFormation — Roles Anywhere | Crear anchor/profile, leer/actualizar/habilitar/deshabilitar y borrar en rollback | Candidato local; permiso efectivo no simulado |
| Runtime — DynamoDB | `DescribeTable`, `PutItem`, `Query` en tabla/GSI previstos | Política efectiva previamente observada; identidad Roles Anywhere no emitida |
| Runtime — administración | CloudFormation, IAM, Roles Anywhere, crear/eliminar tablas | No concedido por política runtime observada; validar tras desplegar |
| DataTester — limpieza sintética | `GetItem`/`DeleteItem` y Query limitada para verificar | Identidad y ejecución no disponibles en esta fase |

La simulación IAM solo sirve como evidencia parcial y no sustituye la
verificación de policies efectivas, permissions boundary, session policy, SCP y
condiciones de ejecución.

## Acción necesaria del administrador AWS

1. Renovar SSO para `improved-train-personal` y obtener identidad STS en la
   cuenta indicada.
2. Obtener la fuente real v2 del template de Permission Sets y el inline policy
   actual del rol Provisioner mediante Identity Center/IAM de solo lectura.
3. Revisar el paquete candidato contra ese baseline y el rol de ejecución;
   retirar acciones no justificadas y aplicar validación de política de IAM.
4. Si aprueba, desplegar una actualización incremental que mantenga intactas
   asignaciones y demás Permission Sets. Confirmar el nuevo ARN/policy efectiva.
5. Renovar SSO de nuevo y repetir las simulaciones y `DescribeStacks` antes de
   crear Change Set alguno.

La aprobación de PKI es una autorización independiente: el PO debe nombrar
custodio principal y suplente, aprobar la ventana y autorizar la generación y
custodia de la CA definitiva. Hasta entonces se permite solo el material
efímero de pruebas locales, ya eliminado.
