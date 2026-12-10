# Captura automática de partidas consultadas — 2026-12-09

Rama `feature/build-intel-auto-capture`, creada tras `git fetch origin` desde
`83a3e0f9c696e38e0bb892b444ef55c58c7681df` (PR #157). Worktree exclusivo
`/data/projects/improved-train-auto-capture`. Continuidad: #155. Sin push,
merge, despliegues ni cambios IAM/CloudFormation. No se modifica Echo UI.

## Integración y comportamiento

Home llama búsqueda/`RecentAsync` para las cinco partidas recientes. La acción
Analizar encuentros abre la ruta de partida y llama
`POST /api/v1/matches/{matchId}/analyze` → `OnDemandAnalysisService.AnalyzeAsync`.
El backend observa **solo el objetivo**, después de validar al propietario;
las partidas usadas como evidencia de familiaridad no generan capturas.
`GET /api/v1/matches/{matchId}`, con o sin owner, usa el mismo servicio;
`GetDetailAsync` cubre el acceso directo sin depender de eventos del navegador.
Cargar búsqueda o recientes nunca solicita timeline ni encola capturas.

Se reutilizan `MatchBuildNormalizer`, `TimelinePurchaseProcessor`,
`DynamoDbBuildRepository`, el cliente Riot, su caché y su limitador.
La lectura histórica es opcional y tiene un presupuesto de 300 ms; al fallar,
se consulta el detalle por el flujo normal. La captura no puede convertir una
consulta válida en error por indisponibilidad de DynamoDB o del spool.

## Cola, recuperación y límites

`DurableBuildCaptureQueue` guarda una proyección normalizada en un directorio
**absoluto y persistente**, privado del usuario del backend, con archivos 0600
y directorio 0700 en Linux. No almacena el payload Riot ni credenciales.
Escribe con flush a disco y renombra antes de aceptar el trabajo. Un bloqueo
exclusivo impide que dos procesos compartan el mismo spool. El `BackgroundService`
procesa una partida a la vez; el pacing de escritura de runtime es configurable
(inicialmente 750 ms entre filas) para moderar el consumo de la tabla Development.
El throttling conserva backoff y no se considera un límite de facturación. La propia colección de archivos es la cola durable,
sin introducir otro broker, servicio AWS o repositorio de snapshots.

La capacidad inicial es 100 trabajos de hasta 1 MiB por trabajo; el mismo Match ID
usa un solo archivo, con nombre SHA-256. Saturación/errores de admisión tienen
métricas y no bloquean la respuesta; una consulta posterior puede volver a
intentar una admisión rechazada. Los trabajos aceptados sobreviven a reinicios.
No se garantiza captura ante pérdida del volumen o fallo físico del disco.
No desplegar el spool en la capa efímera de un contenedor.

Fallos parciales se reintentan con backoff exponencial y jitter; cuatro intentos
por ciclo. Después se conservan estacionados, observables, hasta reconsulta
posterior al backoff o reinicio, que reanuda el ciclo. El apagado propaga
cancelación y conserva el trabajo pendiente. El plazo local inicial es un día;
expiración y archivos corruptos tienen métricas. Los corruptos se aíslan para no
bloquear el resto y se eliminan al vencer. Un cupo diario agotado difiere el
trabajo al siguiente día UTC sin consumir los intentos de persistencia.

## Inventario evaluado

| Grupo | Datos conservados cuando existen |
| --- | --- |
| Partida | Match ID completo, plataforma, routing regional, Game ID, versión completa, parche, cola/mapa/modo/tipo, inicio/fin/creación/duración, esquema `build-v1` y captura UTC |
| Equipos | Team ID, victoria, objetivos baron/champion/dragon/horde/inhibitor/riftHerald/tower con kills/first; ganador y first blood derivables solo si hay evidencia |
| Identidad/composición | PUUID, Participant ID, Team ID, campeón ID/nombre, posiciones, lane y rol original; roles desconocidos no se infieren |
| Rendimiento | K/D/A/resultado, oro ganado/gastado, nivel, minions y neutrales separados, daño total/físico/mágico/verdadero y a campeones, daño recibido por tipo, curación, escudos, mitigación, visión/wards, CC, daño/participación en objetivos y first blood |
| Challenges | Solo lista numérica explícita de indicadores de combate/farmeo/objetivos; no se conservan campos desconocidos |
| Inventario | Slots item0…item6, trinket=slot6, objeto de rol opcional; inventario final separado del historial de adquisiciones |
| Runas/spells | Árbol principal/secundario, keystone cuando identificable, selecciones y vars, fragmentos, IDs de hechizos |
| Compras | ITEM_PURCHASED/SOLD/UNDO/DESTROYED y transformaciones/upgrades soportados; item/before/after, tiempo relativo ms y orden de origen estable |
| Otros eventos | SKILL_LEVEL_UP, CHAMPION_KILL, ELITE_MONSTER_KILL, BUILDING_KILL, WARD_PLACED, WARD_KILL; proyección tipada sin coordenadas ni payload bruto |
| Economía | Muestras reales de oro/XP/nivel/minions por participante, máximo una por intervalo de cinco minutos; sin interpolar ni fabricar diferencias |

Ausencias se conservan nullable en `Performance`; los escalares históricos
correspondientes se escriben NULL. El contrato antiguo del detalle mantiene
sus enteros/bool por compatibilidad, pero no sirve para inferir valores históricos
ausentes. El motor histórico excluye resultados desconocidos. KDA es desconocido
si faltan componentes o si hay cero muertes: no se inventa un cociente finito.

El undo usa beforeId como objeto retirado y afterId como objeto restaurado;
valores 0/0 ambiguos dejan el historial parcial. No se reconstruyen componentes
ni horarios ausentes por heurísticas. La secuencia efectiva y el inventario
final pueden discrepar sin que se fabrique un evento para reconciliarlos.

## Modelo y deduplicación

Se conserva la tabla existente y el GSI `by-build-dimension`, sin índices AWS
nuevos. La partición `MATCH#<MatchId completo>` tiene META, diez participantes,
timeline y proyecciones adicionales. Se mantiene la clave física heredada
`PARTICIPANT#<PUUID>#build-v1`: la validación exige PUUID y Participant ID únicos,
por lo que representa una sola observación por Match ID + Participant ID sin
crear una migración que duplique los registros antiguos. Los eventos usan
orden estable de origen, además de timestamp; nunca Item ID/timestamp solos.
Los eventos adicionales usan `EVENT#SourceOrder`, y las muestras
`FRAME#timestamp#participantId`.

Las escrituras condicionales reutilizan completos y permiten recuperar parciales.
Detalle/timeline tienen estados separados. Un único archivo pendiente por Match ID
limita trabajo simultáneo local; las condiciones de DynamoDB impiden duplicados
ante concurrencia. La configuración actual es para una sola instancia privada;
spools distintos no coordinan llamadas Riot entre réplicas. No se declara un
limitador Riot distribuido.

El cupo combina en una transacción reserva `ADMISSION#namespace#MatchId` y
contador `QUOTA#namespace#día UTC`, máximo configurable de 100 nuevos. Una reserva
repetida no consume cuota y los registros existentes se recuperan aunque el día
esté agotado. Los namespaces de pruebas son exclusivos. Los contadores expiran a
los tres días; reservas duran retención+7 días. Los datos usan TTL desde el fin
de partida y expiración lógica en las consultas. Los 30 días por defecto son una
configuración sintética, **no una retención aprobada por Riot**.

## Borrado operativo

`BuildCapturePrivacyService.DeleteByPuuidAsync` es la entrada interna, sin endpoint
HTTP anónimo. Primero suprime el PUUID en DynamoDB y localiza sus partidas mediante
`PUUID#SHA256` → Match IDs, por Query consistente sin Scan. Borra la partida
completa para retirar relaciones, compras y todas las referencias, y verifica
base y convergencia del GSI. Los mapeos conservan dimensiones y actúan como
manifiesto reanudable hasta terminar la comprobación.

La supresión del PUUID y del Match ID se comprueba transaccionalmente al escribir.
El servicio también elimina trabajos locales que contienen ese PUUID y deja una
marca local hash para impedir su readmisión. Las marcas de supresión no expiran:
su retirada necesita una decisión operativa explícita. Son datos seudónimos, no
identificadores anónimos. El borrado cubre la tabla/spool actuales, no copias de
seguridad o datos externos no inventariados.

`Verified` comprueba los registros indexados por esta implementación.
`LegacyCoverageComplete=false` advierte que los registros anteriores sin índice
PUUID requieren inventario/migración o purga autorizada independiente; no se
atribuye cobertura universal a una consulta sin Scan.

## Configuración y observabilidad

`BuildIntelligence:AutoCapture:Enabled=false`, `RealDataAuthorized=false` y
`SyntheticDataOnly=true` por defecto. El modo sintético solo se permite en
Development y solo admite Match IDs del namespace `QA-`; las pruebas sustituyen
el cliente Riot por mocks. También se comprueban las restricciones al recuperar
el spool. La activación real exige ambas decisiones explícitas: resolver #114 y
autorización PO, antes de cambiar los flags. Persistencia y API histórica siguen
apagadas en appsettings; no hay backfill.

Con captura habilitada, DI exige persistencia y activa el cupo/índice PUUID.
Se conserva DataTesterTemporary con identidad STS exacta, sesiones temporales y
fail-closed al expirar. La renovación requiere reiniciar el proceso aislado con
una nueva sesión SSO; no se carga una identidad administrativa. No se reabre PKI.

`LolAnalyzer.BuildCapture` registra consultas, nuevos/duplicados, completos/
parciales, participantes/eventos, pendientes, saturación, expiración, supresión,
errores, reintentos y cuota. `build.capture.duration` distingue admisión/captura;
la instrumentación HTTP existente mide la respuesta. `/metrics/build-capture`
expone acumulados sin IDs; `/metrics` conserva su contrato anterior.
El observer del repositorio recoge capacidad reportada por AWS y condiciones/
reintentos. Si AWS no desglosa una transacción, se conserva capacidad desconocida,
no un cero inventado; los rechazos condicionales pueden no reportar consumo.

## Validación y costos

Ejecución final focalizada:

- Restore y Build Release de la solución aprobados, cero warnings/errores.
- 65 unitarias pertinentes aprobadas (Build Intelligence, cliente Riot, flujo
  on-demand, durabilidad, cancelación/reinicio, flags, cuota diferida, privacidad
  y corrupción de spool).
- 46 integraciones pertinentes aprobadas; cinco opt-in omitidas en esa pasada.
- DynamoDB Local: dos pruebas de persistencia existentes y la nueva de controles
  aprobadas; controles completos 7/7, incluido borrado interrumpido/reanudado.
  Contenedor y red de pruebas retirados.
- Nuevo end-to-end Development aprobado con DataTester y Riot simulado: 10
  participantes, 100 compras, un skill y diez muestras de frame; 122 filas bajo
  la partida. Inventario/runas/roles/performance/equipos/relaciones comprobados
  tras roundtrip. Diez propietarios adicionales: ninguna escritura nueva.
- Borrado PUUID verificado: 132 registros de datos/índice retirados y GSI
  convergente. Limpieza posterior de las 136 claves propias, incluidos cuota y
  tombstones sintéticos, con lecturas consistentes; ningún manifiesto pendiente.
- `dotnet format`, Compose config y `git diff --check` aprobados.

Cobertura de los dieciséis escenarios requeridos:

| Escenarios | Evidencia |
| --- | --- |
| 1–5: endpoint nuevo, diez participantes, campos, compras y relaciones | `BuildAutoCaptureAwsTests`, `BuildCaptureFieldsTests`, pruebas existentes de `TimelinePurchaseProcessor` y roundtrip AWS |
| 6–8: repetición, diez propietarios y concurrencia | Endpoint local concurrente, AWS diez propietarios sin WRU nuevas, cupo/condiciones en memoria y Local |
| 9–10: fallo de timeline y recuperación | Endpoint con primera respuesta de timeline ausente y retry completo; repositorio con escritura parcial |
| 11: reinicio durante persistencia | Cancelación en callback de persistencia, destrucción de cola y nueva instancia recuperando el archivo confirmado; no se simula fallo físico del volumen |
| 12: cupo | 40 candidatos concurrentes con límite reducido, duplicados y cambio UTC; transacción real en DynamoDB Local |
| 13: credenciales expiradas | `BuildRuntimeIdentityTests.ExpiryAndRecoveryRequireANewIdentityCheck` y fallo histórico aislado del detalle |
| 14: flags | Captura deshabilitada sin trabajos y validación de autorización real/entorno sintético |
| 15: eliminación | Interrupción/reanudación, supresión y verificación consistente/GSI en Local y AWS; purga/supresión del spool en unitarias |
| 16: DynamoDB caído | GET de detalle sigue devolviendo 200 y trabajo durable permanece pendiente |

La primera prueba detectó un error del harness al comprobar una lectura vacía
(`null` en el SDK frente a colección vacía). Se corrigió esa aserción, se
recuperó el manifiesto y se verificó la limpieza; la pasada final pasó completa.
Los artefactos locales están bajo `.artifacts/`, excluidos de Git:
`auto-capture-aws-final.log`, `local-controls-final.log`.
No se ejecuta la suite frontend porque no cambió frontend, ni se repiten los
harnesses históricos AWS ajenos al nuevo flujo.

Comparación de latencia sintética:

| Medida | Resultado |
| --- | ---: |
| F5A anterior, respuesta que esperaba persistencia | 14.358,1 ms |
| Nuevo GET detalle, respuesta | 582,7 ms |
| Nueva persistencia completa en segundo plano | 44.467,5 ms |
| WRU reportadas de captura | 624 |
| RRU iniciales, **incluido polling del harness** | 299 |
| Diez propietarios adicionales | 0 WRU, 152 RRU |
| Atributos de partida + GSI estimados | 100.898 bytes |

No son cargas idénticas ni latencias de producción: ahora hay once filas
adicionales, más campos y protección transaccional. El harness espacia cada
transacción 250 ms para respetar los límites existentes. Se reduce el camino
crítico del usuario, **no** el tiempo total ni el costo de persistencia. Las
624 WRU son `WriteCapacityUnits` de AWS, sin mezclar lecturas; los RRU incluyen
verificaciones de polling y no describen solo consumo de usuarios. Los rechazos
condicionales, borrado y limpieza posteriores no están incluidos en esas cifras.
Las 124 transacciones contienen 133 Put (122 filas, diez lookups y una reserva)
más la actualización del contador; no representan duplicación de participantes.

Proyección piloto, 100 nuevas/día ×30 días: 1.872.000 WRU → USD 1,17; 897.000
RRU iniciales instrumentadas → USD 0,112; diez consultas adicionales por partida,
si ocurren, 456.000 RRU → USD 0,057. A USD 0,625/millón WRU, USD 0,125/millón
RRU y USD 0,25/GB-mes Standard us-east-1, el almacenamiento de partida+GSI
medido sería ~USD 0,076/mes al régimen de 30 días. Para incluir los índices
inversos y cuota no medidos en esos 100.898 bytes se modelan prudentemente
125 KB/partida: ~USD 0,094/mes. Total orientativo **USD 1,38/mes**, o
**USD 1,43/mes** con esas diez consultas. No se aplican franquicias.

Es una proyección del fixture, no una cota: más eventos/muestras/bytes,
actualizaciones de parciales, rechazos, reintentos, borrados, supresiones retenidas,
TTL retrasado, tráfico de otros usuarios y servicios pueden aumentar el costo.
Excluye cómputo, CloudWatch, backups, impuestos y transferencia. La meta USD5 no
es un límite de facturación; tampoco se validó rendimiento bajo carga sostenida.

Reproducción local focalizada:

```bash
dotnet restore LolAnalyzer.slnx
dotnet build LolAnalyzer.slnx -c Release --no-restore
dotnet test apps/api/tests/LolAnalyzer.UnitTests -c Release --no-build --filter 'FullyQualifiedName~Build|FullyQualifiedName~RiotApiClientTests|FullyQualifiedName~OnDemand'
dotnet test apps/api/tests/LolAnalyzer.IntegrationTests -c Release --no-build --filter 'FullyQualifiedName~Build|FullyQualifiedName~Stateless'
```

El nuevo test AWS exige `BUILD_INTEL_AUTO_CAPTURE_AWS_OPT_IN=true`,
`BUILD_INTEL_AWS_ACCOUNT=549509005555`, `BUILD_INTEL_AWS_REGION=us-east-1`,
`BUILD_INTEL_AWS_TABLE=improved-train-builds-dev`, rol DataTester exacto mediante
`BUILD_INTEL_AWS_ROLE` y un directorio absoluto privado para
`BUILD_INTEL_MANIFEST_DIRECTORY`. Se selecciona solo
`BuildAutoCaptureAwsTests.SyntheticDetailEndpointPersistsInBackgroundAndCleansOnlyItsOwnKeys`.
Verifica STS, registra cada clave antes de escribir y limpia únicamente su
namespace. Si falla la limpieza, recuperar primero su manifiesto; no ejecutar
otro ciclo ni hacer Scan/borrados amplios. No usar el antiguo caso AWS F5A como
reproducción del flujo actual: aquella captura síncrona desde Recent fue sustituida.

Fuentes oficiales verificadas durante esta entrega:
[políticas Riot](https://developer.riotgames.com/policies/general),
[League y custom](https://developer.riotgames.com/docs/lol#game-policy),
[Match-V5](https://developer.riotgames.com/apis#match-v5),
[precios DynamoDB](https://aws.amazon.com/dynamodb/pricing/).
La revisión técnica de estas fuentes no resuelve #114 ni acredita aprobación.

## Pendientes para datos reales

Resolver #114 con evidencia de registro/uso, retención, tratamiento de terceros y
atribución; autorización explícita PO y clave apropiada; preparar el volumen
privado persistente y operación de borrado; inventariar cualquier registro previo
sin índice; reinicio con sesión temporal aislada vigente; medir carga y costos
reales antes de operar desatendido. Una identidad permanente sigue aplazada,
pero será necesaria para operación pública/desatendida.
