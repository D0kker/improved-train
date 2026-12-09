# Harness F4B.4A

El escenario de integración reutiliza `DynamoDbBuildRepository` y un cliente
inyectado. Genera identificadores sintéticos únicos, diez participantes y una
timeline; ejercita escrituras idempotentes y concurrentes, actualización de
parciales, consultas paginadas, segmentación, TTL y limpieza por clave.
El manifiesto se escribe antes de cada PutItem y se conserva si la limpieza
falla. Los reintentos y las peticiones están acotados; la concurrencia de
escrituras de la prueba es dos y la limpieza es secuencial. La telemetría
registra resultados, latencias y capacidad por tabla e índice para escrituras,
consultas, borrado y lecturas de verificación. Las respuestas sin datos de
capacidad se registran como desconocidas.

Ejecución local: `scripts/test-dynamodb-local.sh`. El modo AWS está omitido por
defecto y prohibido en CI. Su conexión requiere perfil SSO dedicado, validación
STS de cuenta y rol, región `us-east-1`, y tabla exacta de Development.

Comando para una ejecución posterior autorizada (no se ejecutó en F4B.4A):

```sh
BUILD_INTEL_AWS_OPT_IN=true \
BUILD_INTEL_AWS_PROFILE=improved-train-data-tester \
BUILD_INTEL_AWS_ACCOUNT=549509005555 \
BUILD_INTEL_AWS_REGION=us-east-1 \
BUILD_INTEL_AWS_TABLE=improved-train-builds-dev \
BUILD_INTEL_AWS_ROLE=AWSReservedSSO_ImprovedTrain-DataTester_ad0ac0c968aee73d \
BUILD_INTEL_MANIFEST_DIRECTORY=/tmp/build-intel-harness-manifests \
dotnet test apps/api/tests/LolAnalyzer.IntegrationTests/LolAnalyzer.IntegrationTests.csproj \
  -c Release --filter FullyQualifiedName~BuildHarnessAwsTests --logger 'console;verbosity=detailed'
```

Usar `BUILD_INTEL_AWS_CASE=reference` para el benchmark unitario de F4A.1 y
`BUILD_INTEL_AWS_CASE=aggregates` para las estadísticas y controles negativos.
El valor predeterminado `scenario` ejecuta las pruebas de persistencia. Ejecutar
los casos secuencialmente y comprobar que el directorio está vacío entre casos.
Guardar los manifiestos AWS en un directorio privado y persistente dedicado,
por ejemplo `~/.local/state/improved-train-f4b4c/manifests`.

Para recuperar una limpieza interrumpida, repetir el comando anterior con
`BUILD_INTEL_CLEANUP_MANIFEST` apuntando a un manifiesto `build-harness-*.json`
dentro de ese directorio. La recuperación valida la tabla, el identificador de
ejecución y todas las claves antes de eliminar. Verifica cada ausencia con
lectura consistente; conserva el manifiesto si alguna operación falla.

La prueba AWS puede necesitar permisos específicos de lectura y borrado para
limpieza selectiva, distintos de la política runtime. No se infieren permisos
efectivos ni se activa la persistencia real, la ingesta o la API histórica.
