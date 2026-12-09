# F4C.2 — aprovisionamiento de identidad runtime en Development

Estado de ejecución: **NO-GO para cerrar F4C** hasta la aprobación explícita
de generación y custodia definitiva de la CA y la resolución de permisos.
La fase local parte de `2062da7b3bb194c311646c62000cfd322d9ab2b1`.
El [runbook PKI](BUILD_INTELLIGENCE_F4C2_PKI.md) define la ceremonia, los
controles negativos y el apagado por IaC. El
[paquete único de permisos candidato](../infrastructure/aws/build-intelligence-f4c2-permission-set.candidate.json)
y su [evidencia de preflight](BUILD_INTELLIGENCE_F4C2_PERMISSIONS.md)
quedan para revisión del administrador.

## Revisión de la candidata

La plantilla declara únicamente Trust Anchor, rol IAM y Profile. El rol confía
en `rolesanywhere.amazonaws.com` para `sts:AssumeRole`,
`sts:SetSourceIdentity` y `sts:TagSession`. `ArnEquals` enlaza el ARN
canónico del anchor y `StringEquals` exige la cuenta 549509005555 y las
coincidencias exactas del CN y SAN URI. No hay `IfExists` ni comodines en el
trust. Los atributos del perfil mapean `x509Subject/CN` y `x509SAN/URI`.
Las referencias CloudFormation establecen el orden anchor → rol → perfil.

El perfil enumera un solo rol, limita sesiones a 900 s y no acepta nombres
de sesión del solicitante. El parámetro `EnableRuntimeIdentity=false`
deshabilita los dos recursos iniciales. El rol adjunta solo
`improved-train-builds-runtime-dev`, la política de DynamoDB Development.
STS confirmó Provisioner y DataTester en la cuenta esperada. La versión
predeterminada v1 de la política runtime tiene cero asociaciones. Su
documento efectivo concede PutItem y DescribeTable en la tabla objetivo y
Query en esa tabla y el GSI `by-build-dimension`. Carece de GetItem y
DeleteItem y no concede acceso a otros proyectos. Reconfirmar esta versión
justo antes del ChangeSet y tras aprovisionar.
[Modelo de confianza de AWS](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/trust-model.html).

## Escenario ejecutable preparado

`scripts/test-build-intel-runtime-aws.sh --authorized-f4c2` se usa después
de aprobar PKI, aprovisionar y habilitar por IaC. Toma `BUILD_INTEL_PKI_DIR`,
`BUILD_INTEL_PKI_GID` y el nombre exacto del rol DataTester en
`BUILD_INTEL_AWS_ROLE`. Ejecuta el entrypoint de pruebas en un contenedor
sin puertos publicados ni montajes de SSO.

La fase runtime usa el mismo proveedor de credenciales y repositorio que el
backend. Verifica la tabla, registra las claves antes de escribir, persiste
12 registros de una partida sintética y comprueba idempotencia. Consulta el
GSI de forma acotada cada 30 segundos hasta observar dos sesiones distintas
verificadas por STS y una consulta exitosa con la sesión renovada. El timeout
del test es de 20 minutos. Los metadatos de sesión se limitan a ordinal,
verificación y vencimiento.

La fase de limpieza usa exclusivamente DataTester desde el host. Valida
que el manifiesto pertenece a la ejecución runtime, elimina solo sus claves,
verifica cada ausencia con GetItem consistente y comprueba convergencia
mediante una Query del GSI. Solo entonces retira el manifiesto. Si se
interrumpe la prueba, comprobar que el contenedor terminó y conservar el
directorio que imprimió el script. Para recuperar la limpieza:

```sh
BUILD_INTEL_RUNTIME_OPT_IN=true BUILD_INTEL_RUNTIME_PHASE=cleanup \
BUILD_INTEL_RUNTIME_ACCOUNT=549509005555 BUILD_INTEL_RUNTIME_REGION=us-east-1 \
BUILD_INTEL_RUNTIME_TABLE=improved-train-builds-dev \
BUILD_INTEL_RUNTIME_MANIFEST_DIRECTORY=/ruta/persistente/del/manifiesto \
BUILD_INTEL_AWS_OPT_IN=true BUILD_INTEL_AWS_PROFILE=improved-train-data-tester \
BUILD_INTEL_AWS_ROLE=AWSReservedSSO_ImprovedTrain-DataTester_ad0ac0c968aee73d \
dotnet test apps/api/tests/LolAnalyzer.IntegrationTests -c Release \
  --filter FullyQualifiedName~BuildRuntimeAwsTests --logger 'console;verbosity=detailed'
```

Mantener activa la prueba de readiness en el contenedor API aislado si se
quiere corroborar el comportamiento HTTP de forma paralela. Para pruebas
negativas y recuperación usar el procedimiento de PKI y no ejecutar la fase
de datos con un certificado de control.

## Costos y estado de la validación

El modelo F4C usa una CA bajo custodia del operador. Roles Anywhere y STS
no agregan cargo directo. Una prueba real añade el consumo acotado de 12
escrituras iniciales de tabla, su GSI, las comprobaciones de idempotencia y
lectura, y la limpieza. El costo exacto depende de las respuestas observadas.
En F4C.2 aún no se ejecutaron esas operaciones remotas.
[Roles Anywhere y precios](https://aws.amazon.com/iam/roles-anywhere/).

## Evidencia local y estado AWS

Build Release y suite backend aprobaron 149 unitarias y 60 integraciones.
DynamoDB Local aprobó los dos casos opt-in, incluido el ejercicio runtime
y la limpieza con clientes separados. El contenedor de pruebas compiló y
omitió el caso AWS en una ejecución sin red ni opt-in. La primera compilación
de la imagen detectó que xUnit v3 requiere generar apphost. Se corrigió y
la compilación posterior pasó. La plantilla pasó cfn-lint y ValidateTemplate,
que devolvió `CAPABILITY_NAMED_IAM`.

`DescribeStacks` sobre el stack runtime devolvió `AccessDenied`. Esta sesión
no ha creado el stack ni ha cambiado Trust Anchor o Profile. Su posible
estado previo no pudo verificarse mediante esa consulta. No hay credenciales
runtime emitidas, renovación remota ni datos de prueba AWS de esta fase
que limpiar. Las pruebas negativas remotas y el apagado por IaC quedan
condicionados al aprovisionamiento. En el preflight final, STS y el simulador
IAM no pudieron renovar el token SSO vencido del perfil `improved-train-personal`;
la matriz efectiva queda sin verificar hasta renovar SSO y repetir las lecturas.
La aprobación del PO para generar y custodiar la CA definitiva también sigue
pendiente.
