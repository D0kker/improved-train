# F4C — runtime y permisos candidatos de provisioning

La [plantilla independiente](../infrastructure/aws/build-intelligence-roles-anywhere.yaml)
declara un trust anchor, un perfil y un rol de runtime. Los tres ARN
(`TrustAnchorArn`, `ProfileArn` y `RuntimeRoleArn`) identifican los recursos
que espera `CreateSession`.

- `CaCertificatePem` recibe el certificado público PEM de una CA privada
  autogestionada de hasta 4.096 bytes. AWS requiere `CA:TRUE`, uso de clave
  `keyCertSign` y firma SHA-256 o superior. La clave privada de la CA se
  custodia fuera del stack. [Modelo de confianza de AWS](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/trust-model.html) ·
  [Cuotas de CloudFormation](https://docs.aws.amazon.com/AWSCloudFormation/latest/UserGuide/cloudformation-limits.html)
- `RuntimeCertificateCommonName` y `RuntimeCertificateSanUri` deben coincidir
  con el CN y el primer SAN de tipo URI del certificado del workload. El trust
  también exige la cuenta y el ARN canónico del anchor. Conviene que el
  certificado tenga un solo CN y un solo SAN URI. [Mapeo de atributos de AWS](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/attribute-mapping-and-trust-policy.html)
- `improved-train-builds-runtime-dev` es el nombre exacto de la política
  existente y del nuevo rol dedicado. CloudFormation requiere
  `CAPABILITY_NAMED_IAM`. El perfil enumera solo ese rol y limita sus propias
  sesiones a 900 s. No se admite asociar el rol a otros perfiles.
- `EnableRuntimeIdentity` inicia en `false`. La activación posterior cambia
  únicamente el anchor y el perfil, tras validar los materiales de PKI.
  [CreateSession](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/authentication-create-session.html)

## Permisos candidatos

Revisar estos permisos para el rol de ejecución de CloudFormation al preparar
el primer Change Set autorizado. El operador del Change Set necesita permisos
de CloudFormation sobre el stack F4C y `iam:PassRole` para ese rol de ejecución
con `iam:PassedToService = cloudformation.amazonaws.com`.
[Rol de servicio de CloudFormation](https://docs.aws.amazon.com/AWSCloudFormation/latest/UserGuide/using-iam-servicerole.html)

| Operación | Acciones candidatas | Alcance |
| --- | --- | --- |
| Crear anchor y perfil, y configurar sus mapeos | `rolesanywhere:CreateTrustAnchor`, `CreateProfile` | `Resource: "*"` para acciones sin alcance por recurso en la referencia de AWS. Limitar a la región del stack con `aws:RequestedRegion`. |
| Leer, actualizar, habilitar, deshabilitar o eliminar recursos del stack, incluido rollback | `rolesanywhere:GetTrustAnchor`, `UpdateTrustAnchor`, `EnableTrustAnchor`, `DisableTrustAnchor`, `DeleteTrustAnchor`, `GetProfile`, `UpdateProfile`, `EnableProfile`, `DisableProfile`, `DeleteProfile`, `PutAttributeMapping`, `DeleteAttributeMapping`, `TagResource`, `UntagResource`, `ListTagsForResource` | ARN canónico del anchor o del perfil según corresponda. Para el primer aprovisionamiento, acotar a cuenta, región y tipo de recurso mientras CloudFormation asigna los IDs. |
| Gestionar el rol de runtime | `iam:CreateRole`, `GetRole`, `UpdateAssumeRolePolicy`, `DeleteRole`, `ListAttachedRolePolicies`, `AttachRolePolicy`, `DetachRolePolicy`, `TagRole`, `UntagRole` | ARN exacto del rol F4C. Para attach y detach, exigir además `iam:PolicyARN` igual al ARN de la política runtime existente. |
| Asociar el rol al perfil | `iam:PassRole` | ARN exacto del rol F4C con `iam:PassedToService = rolesanywhere.amazonaws.com`. |
| Inicializar el servicio en la cuenta, si procede | `iam:CreateServiceLinkedRole` | Permiso de primer uso condicionado con `iam:AWSServiceName = rolesanywhere.amazonaws.com`. |

La matriz es una candidata para revisar contra los handlers y el flujo de
creación, actualización y rollback de CloudFormation. La suficiencia de estos
permisos queda pendiente de validación en AWS.
[Autorización de IAM Roles Anywhere](https://docs.aws.amazon.com/service-authorization/latest/reference/list_rolesanywhere.html) ·
[Autorización de IAM](https://docs.aws.amazon.com/service-authorization/latest/reference/list_awsidentityandaccessmanagementiam.html) ·
[Política administrada de referencia de AWS](https://docs.aws.amazon.com/aws-managed-policy/latest/reference/AWSRolesAnywhereFullAccess.html)
