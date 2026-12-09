# F4C — identidad autónoma de runtime

Propuesta para worker-1 y DynamoDB Development en la cuenta 549509005555,
región us-east-1. La infraestructura se entrega como candidata para revisión
del PO. #114 conserva el bloqueo para ingesta real, backfill y API pública.

| Alternativa | Seguridad y disponibilidad | Costos y operación |
| --- | --- | --- |
| Roles Anywhere y CA privada autogestionada | Certificado propio del workload y sesiones de 15 minutos. Depende de conectividad AWS, hora correcta y vigencia del certificado. | AWS publica Roles Anywhere sin cargo adicional en regiones compatibles. Custodia, renovaciones, revocación, copias cifradas y guardia son trabajo del operador. |
| Federación OIDC | Segura con emisor confiable, tokens breves y coincidencia estricta de issuer, audiencia y sujeto. Un fallo del emisor interrumpe la renovación. | Depende del emisor. worker-1 carece de un emisor de workload verificado. Introducir uno agregaría mantenimiento y posibles cargos. |
| Rol nativo Lambda o ECS | La plataforma entrega sesiones temporales. Usar rol de ejecución Lambda o rol de tarea ECS separado del rol de arranque de la tarea. | Depende de una migración. El cómputo, red, registros y operación tienen costo propio. |
| Access keys IAM | Una clave exfiltrada dura hasta su revocación. Rotación manual y mayor exposición de secretos. | La clave no requiere una CA. El riesgo y la rotación manual desaconsejan esta opción. |

Roles Anywhere utiliza la CA local y AWS STS; no requiere AWS Private CA.
Incremento AWS recurrente previsto para la identidad: USD 0 en el diseño base,
sin almacenamiento de auditoría contratado ni costos de emisión administrada.
DynamoDB sigue como costo variable principal. Logs exportados, alertas, hardware
para custodia, almacenamiento de backups de la CA y horas de operación se
presupuestan aparte si se incorporan. Ver la medición de [F4B.4C](BUILD_INTELLIGENCE_F4B4C_RESULTS.md).
[Disponibilidad y costo de Roles Anywhere](https://aws.amazon.com/about-aws/whats-new/2022/07/aws-identity-and-access-management-iam-roles-anywhere-for-workloads-outside-aws/).

## Identidades separadas

| Identidad | Uso |
| --- | --- |
| Administrador personal | Gestión humana, custodia de autorización y respuesta a incidentes |
| `improved-train-personal` | Provisioning con SSO y permisos explícitos |
| `improved-train-data-tester` | Harness autorizado y limpieza sintética |
| `improved-train-builds-runtime-dev` | Backend y sonda de disponibilidad de DynamoDB |

La revisión de solo lectura con el perfil provisioning confirmó la versión
predeterminada v1 de la política runtime, con PutItem y DescribeTable para la
tabla y Query para la tabla y su índice. La plantilla adjunta esa política
existente al rol dedicado. La política no incluye operaciones IAM,
CloudFormation, Roles Anywhere, eliminación de registros o tablas, ni otros
recursos. Controlar cambios futuros en la política administrada como parte de
la revisión de seguridad.

## Conexión y renovación

`BuildIntelligence:Runtime:Mode` admite `Disabled`, `Local`, `RolesAnywhere`,
`NativeEcs` y `NativeLambda`. Los clientes simulados se inyectan por
`IDynamoDbStore` y los tests SSO conservan el perfil fijo DataTester y su
verificación de identidad en `HarnessConnection`. Local exige Development,
loopback HTTP y una tabla con prefijo de pruebas. Los modos AWS fijan la cuenta,
región, tabla y rol de Development. ECS selecciona exclusivamente la URI
relativa de credenciales de tarea. Lambda usa las credenciales temporales del
entorno administrado. Ambos modos futuros requieren desplegar el trust nativo
adecuado en AWS.

En worker-1 el SDK carga el archivo dedicado y construye directamente
`ProcessAWSCredentials` con el helper fijado. Delega el caché y la renovación
en el SDK, con renovación anticipada de dos minutos. Cada nuevo conjunto
temporal se verifica con GetCallerIdentity antes de firmar la operación.
La misma sesión verificada se entrega al firmante. STS y DynamoDB usan endpoints
del SDK para us-east-1 y omiten sobreescrituras de endpoints. No se consulta una
cadena global de credenciales. En fallo de emisión, identidad o expiración, se
rechaza la operación y la sonda devuelve estado no saludable. El proceso vuelve
a usar el proveedor seleccionado en la siguiente solicitud y valida la nueva
sesión si se recupera. Las respuestas exponen un mensaje genérico.

Con `Runtime:ProbeEnabled=true` se permite validar autenticación y tabla
mediante DescribeTable en `/health/ready`, con API histórica y persistencia
apagadas. Mantener la sonda privada. Monitorizar disponibilidad y expiración
del certificado en el host, y eventos CreateSession en el registro de
auditoría que use la cuenta. Nunca guardar la salida del credential process,
los argumentos sensibles del helper ni la configuración completa en logs.

Fuentes oficiales: [inicio de Roles Anywhere](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/getting-started.html),
[credential helper](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/credential-helper.html),
[integración con SDK](https://docs.aws.amazon.com/sdkref/latest/guide/access-rolesanywhere.html)
y [modelo de confianza](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/trust-model.html).

## ChangeSet candidato para revisión

Stack `improved-train-runtime-identity-dev`, tipo `CREATE`, nombre
`f4c-runtime-identity-dev-initial`, capability `CAPABILITY_NAMED_IAM`.
Debe mostrar tres adiciones: trust anchor, perfil y rol. Pasar como parámetro
solo el certificado **público** de la CA. El anchor y el perfil quedan
deshabilitados con `EnableRuntimeIdentity=false` para la revisión inicial.
Los defaults del CN y SAN deben coincidir con el procedimiento de emisión.
Usar el [alcance de permisos propuesto](BUILD_INTELLIGENCE_F4C_PROVISIONING.md)
para revisar el rol de ejecución antes de crear el ChangeSet.

Después de la autorización, verificar la cuenta con STS, confirmar que se
mantiene la política runtime v1 revisada y construir el JSON de parámetros
fuera del repositorio con el PEM público. Ejemplo de creación futura:

```sh
umask 077
jq -n --rawfile ca /ruta/privada/ca.crt '[
  {ParameterKey:"CaCertificatePem", ParameterValue:$ca},
  {ParameterKey:"EnableRuntimeIdentity", ParameterValue:"false"}
]' > /ruta/privada/f4c-parameters.json

aws cloudformation create-change-set \
  --profile improved-train-personal --region us-east-1 \
  --stack-name improved-train-runtime-identity-dev \
  --change-set-name f4c-runtime-identity-dev-initial --change-set-type CREATE \
  --capabilities CAPABILITY_NAMED_IAM \
  --role-arn "$F4C_CLOUDFORMATION_EXECUTION_ROLE_ARN" \
  --template-body file://infrastructure/aws/build-intelligence-roles-anywhere.yaml \
  --parameters file:///ruta/privada/f4c-parameters.json
```

Revisar el ChangeSet y, tras aprobarlo, configurar los tres ARN de salida en
un directorio protegido para el Compose aislado. Habilitar el anchor y el
perfil mediante un ChangeSet posterior, y comprobar en el contenedor que STS
devuelve el rol esperado y que la sonda DescribeTable pasa. Validar renovación
tras dos ventanas de sesión y el rechazo de un certificado de control con
CN o SAN incorrecto. El alcance de lectura se comprueba con una consulta
acotada si está autorizada. Mantener las banderas de datos reales apagadas.
El apagado operativo consiste en deshabilitar el perfil y el anchor,
revocar sesiones activas si se requiere contención inmediata y retirar el
contenedor candidato.

## Validación de la candidata

cfn-lint 1.62.0 aprobó las dos plantillas en us-east-1 y ValidateTemplate
confirmó CAPABILITY_NAMED_IAM. Pasaron 149 unitarias, 59 integraciones, los dos casos con DynamoDB Local y
la revisión del diff. Se comprobó el contrato de readiness en HTTP
con perfil ausente, el rechazo de sesiones incorrectas y la recuperación
simulada sin fallback. La prueba del contenedor se ejecutó aislada con PKI
efímera. La prueba real de CreateSession y renovación queda pendiente del
aprovisionamiento autorizado. [Docker y PKI](BUILD_INTELLIGENCE_F4C_PKI.md).
