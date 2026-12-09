# F5A — validación sintética Development (2026-12-09)

Estado: **GO técnico para cerrar F5A sintética**. #114 sigue bloqueando toda ingesta
Riot real, backfill y API pública. IAM Roles Anywhere y PKI siguen aplazados en #155.
No se modificó infraestructura AWS ni el throughput de la tabla.

## Conexión temporal

STS con `improved-train-data-tester` confirmó cuenta `549509005555` y el rol
`AWSReservedSSO_ImprovedTrain-DataTester_ad0ac0c968aee73d`. El modo
`DataTesterTemporary` solo acepta cuenta, región, tabla, rol exacto y las tres
variables de una sesión STS; verifica la identidad antes de usar DynamoDB.
El lanzador [run-datatester-backend.py](../scripts/build-intel/run-datatester-backend.py)
exporta la sesión DataTester en memoria, oculta `~/.aws` mediante Bubblewrap,
no monta la caché SSO administrativa, suprime la clave Riot, mantiene la
persistencia y la API Build Intelligence apagadas y escucha solo en
`127.0.0.1:18083`. `/health/ready` respondió HTTP 200. Se cerró el proceso
tras la prueba. Las credenciales expiran; volver a ejecutar el mismo comando
las renueva, previa renovación de SSO con `aws sso login --profile improved-train-data-tester`
si STS ya no responde.

```bash
TMPDIR=/home/dokker/.cache/build-intel-f5a-tmp dotnet build LolAnalyzer.slnx -c Release -p:ArtifactsPath=/home/dokker/.cache/build-intel-f5a-artifacts -p:UseSharedCompilation=false --no-restore
scripts/build-intel/run-datatester-backend.py /home/dokker/.cache/build-intel-f5a-artifacts/bin/LolAnalyzer.Api/release/LolAnalyzer.Api.dll
curl -fsS http://127.0.0.1:18083/health/ready
```

La prueba de captura usa el propio `OnDemandAnalysisService`, normalizador y
repositorio DynamoDB, con un `IRiotApiClient` simulado en memoria. El harness
registra cada clave prospectiva en un manifiesto persistente antes de escribir.
Un fallo conserva el manifiesto para recuperación manual; una ejecución nueva
se niega a escribir mientras exista uno pendiente. La limpieza borra solo
claves del manifiesto, comprueba cada ausencia con lectura consistente y espera
la convergencia del GSI.

## Evidencia end-to-end

Fixture principal: 10 participantes distintos, dos equipos de cinco, cinco
roles con rivales únicos, campeones, resultados, KDA, inventarios de siete
posiciones, runas, hechizos, parche `16.1`, cola `420` y 100 eventos de compra,
venta, undo y transformación, con timestamps empatados. El detalle y el
timeline se consultaron una vez a los mocks. Persistieron 111 filas: una de
partida, diez de participantes y cien de timeline. Se reconstruyeron las 100
acciones, diez por participante, y se verificaron compañeros, adversarios,
rivales de línea, resultado, inventario, runas, orden estable y completitud.
Las diez consultas repetidas no llamaron otra vez a los mocks ni escribieron
filas adicionales. Una segunda partida parcial pasó de detalle completo y
timeline incompleto a ambos completos. La consulta histórica recuperó dos
observaciones del rol MIDDLE y calculó una victoria.

| Medición para fixture principal de 100 eventos | F5A | Referencia F4B.4 |
| --- | ---: | ---: |
| WRU tabla, reportado por DynamoDB | 121 | 111 |
| WRU GSI, reportado por DynamoDB | 20 | 10 |
| WRU total | 141 | 121 |
| Almacenamiento tabla + GSI, estimado por atributos | 70.613 bytes | 52.229 bytes |
| RRU tabla, consulta inicial incluida la captura | 6,5 | no comparable |
| RRU tabla, diez consultas repetidas y una lectura de verificación | 65,5 | no comparable |
| Latencia consulta inicial | 14.358,1 ms | no comparable |
| Latencia diez consultas repetidas | 1.619,7 ms | no comparable |

Los RRU iniciales incluyen búsquedas de snapshot y estado de completitud. Los
RRU repetidos incluyen 21 `Query`: cada una de las diez consultas leyó
snapshot y estado META, y la aserción final leyó otro snapshot. No hubo
llamadas redundantes al mock Riot. El almacenamiento es estimación del tamaño
de los atributos DynamoDB, no una métrica de facturación. La referencia F4B.4
usaba también diez participantes y cien eventos. No se hizo prueba de carga.

El escenario adicional de recuperación escribió 13 claves nuevas y actualizó
sus filas de participante/meta; el harness eliminó **124 claves** creadas por
ambas partidas. Las 124 lecturas consistentes devolvieron ausencia, cinco
consultas por dimensión confirmaron convergencia del GSI y no quedó manifiesto.
El resultado se registró en
`/home/dokker/.cache/build-intel-f5a-final.log` (artefacto local, fuera de Git).

## Validaciones

- Release: 154 unitarias y 62 integraciones aprobadas; siete pruebas opcionales
  quedaron omitidas por sus propios opt-in, incluidos AWS/Local en esa pasada.
- DynamoDB Local: dos pruebas aprobadas; el contenedor y volumen se eliminaron.
- AWS Development sintético: escenario final aprobado. Una aserción añadida
  detectó una fixture con ventas sin compras previas por participante; se
  corrigió y verificó. Cada ciclo eliminó sus claves por manifiesto.
- `git diff --check`: aprobado.

Comando de repetición AWS (solo con autorización de datos sintéticos y SSO
DataTester vigente):

```bash
BUILD_INTEL_AWS_OPT_IN=true BUILD_INTEL_AWS_ACCOUNT=549509005555 \
BUILD_INTEL_AWS_REGION=us-east-1 BUILD_INTEL_AWS_TABLE=improved-train-builds-dev \
BUILD_INTEL_AWS_PROFILE=improved-train-data-tester \
BUILD_INTEL_AWS_ROLE=AWSReservedSSO_ImprovedTrain-DataTester_ad0ac0c968aee73d \
BUILD_INTEL_AWS_CASE=f5a \
BUILD_INTEL_MANIFEST_DIRECTORY=/home/dokker/.cache/build-intel-f5a-manifests \
TMPDIR=/home/dokker/.cache/build-intel-f5a-tmp \
dotnet test apps/api/tests/LolAnalyzer.IntegrationTests/LolAnalyzer.IntegrationTests.csproj \
-c Release -p:ArtifactsPath=/home/dokker/.cache/build-intel-f5a-artifacts \
-p:UseSharedCompilation=false --no-restore --filter 'FullyQualifiedName~BuildHarnessAwsTests' \
--logger 'console;verbosity=detailed'
```

Pendiente para activación controlada: resolver #114 y autorizar expresamente
Riot real, ingesta y API pública. La conexión temporal no renueva credenciales
en caliente: se reinicia el proceso aislado para obtener una nueva sesión SSO.
