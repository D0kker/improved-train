# BUILD-INTEL — preparación AWS 4A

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
