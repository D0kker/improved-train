# F4B.4 — estado parcial de integración AWS

Estado: NO-GO. La integración AWS y el harness opt-in siguen pendientes.

El stack Development está en CREATE_COMPLETE. La tabla y el índice
`by-build-dimension` están ACTIVE, con PAY_PER_REQUEST y límites de 10 WRU/s
y 20 RRU/s por tabla y por índice. SSE está habilitado con KMS; TTL está
habilitado sobre `expiresAt`; PITR está desactivado. Las etiquetas Project,
Environment, ManagedBy y DataClass se comprobaron mediante ListTagsOfResource.

Las políticas administradas runtime y provisioning existen en v1 y no están
asociadas a usuarios, grupos ni roles. Runtime permite PutItem y DescribeTable
en la tabla, y Query en la tabla y el índice; no concede GetItem ni DeleteItem.
Provisioning limita la creación a la tabla y etiquetas previstas y contiene
acciones de mantenimiento de tabla, TTL y backups.

STS confirmó las identidades SSO ImprovedTrain-Provisioner y
ImprovedTrain-DataTester en la cuenta 549509005555, región us-east-1. El perfil
DataTester reutiliza la sesión worker-1. Un GetItem consistente sobre una clave
de preflight devolvió 1 RRU y no modificó datos. Los permisos efectivos de
escritura y limpieza no han sido comprobados. SimulatePrincipalPolicy sobre el
rol DataTester devolvió AccessDenied con ambas identidades; ListRolePolicies y
ListAttachedRolePolicies sobre ese rol también devolvieron AccessDenied con
Provisioner. No se puede concluir por ello que PutItem o DeleteItem estén
denegados; tampoco se puede comparar íntegramente DataTester con runtime.

Validación local: build Release correcto, 138 unitarias y 45 integraciones
aprobadas, más una prueba opt-in correcta contra DynamoDB Local oficial.
No se ejecutaron escrituras sintéticas en AWS; consumo observado: 1 RRU de
lectura consistente. No hay registros de esta ejecución que limpiar. La
estimación monetaria efectiva no se calculó; F4A.1 documenta los supuestos.

Pendiente: implementar el harness con manifiesto durable, identidad fail-closed,
telemetría, límites y limpieza recuperable; ejecutar la matriz sintética real,
medir capacidad y comprobar limpieza por clave. #114 sigue bloqueando el uso de
datos reales, ingesta y API pública.
