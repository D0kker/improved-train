# DATA-SEEDER-02 — PostgreSQL sin cuota diaria opcional

`BuildIntelligence:PostgreSql:DailyNewMatchLimit` acepta `0` (sin cuota diaria de
persistencia) o un entero positivo (máximo de Match ID nuevos admitidos por día
UTC). Negativos fallan al arrancar. El valor predeterminado sigue siendo 100;
el manifiesto privado de 8082 utiliza 0. No es una cuota de Riot ni un permiso
para aumentar sus límites de solicitudes.

`TryAdmitAsync` conserva transacción, advisory lock y registro único en
`capture_admissions` en ambos modos. Con 0 omite únicamente el conteo/rechazo
por cuota. Con valor positivo, una reserva que excede la cuota se revierte sin
modificar admisiones existentes. Repetir una identidad admitida no consume otra
plaza. Conservar el ledger permite volver al modo limitado sin perder el
histórico. No hay migraciones ni cambios de esquema; DynamoDB queda intacto.

La cola, supresiones de privacidad, capacidad, retención, cancelación, límites
Riot y reintentos existentes no cambian. Hay un solo crawler, con 45 segundos
entre iteraciones. El checkpoint indica consultas realizadas; **no certifica
persistencia**: la API captura de forma asíncrona y una cola llena puede rechazar
una consulta. Las métricas del backend y las tablas son la evidencia final.

## Recuperación selectiva de trabajos diferidos

El trabajador anterior aplazaba una denegación de cuota hasta `00:00:01 UTC`
del día siguiente, sin aumentar intentos. El script de mantenimiento reconoce
esa firma, intentos 0, fecha futura y vigencia dentro de la retención activa.
No reactiva aparcados de autorización ni modifica snapshots. Primero verificar
`quota_rejected`, ledger y spool. Trabajar sobre una copia **offline**, con la
API detenida al devolver los archivos; nunca editar el spool vivo.

```sh
python3 scripts/recover_quota_deferrals.py --offline-spool /ruta/copia-privada --retention-days 30
python3 scripts/recover_quota_deferrals.py --offline-spool /ruta/copia-privada --retention-days 30 --apply
```

El script solo cambia `NextAttemptAt` atómicamente y no llama a Riot. Guardar
backup de DB y cola, preservar propietario/permisos y restaurar exclusivamente
los archivos identificados. No copiar a Git checkpoints, spools ni datos reales.
Las consultas rechazadas por capacidad requieren una consulta posterior del
detalle, una vez liberada la cola; no se inventan trabajos sin su snapshot válido.

## Crawler operativo

Se versiona una copia del crawler operativo con `--replay-file` opcional para
reconsultar IDs previamente vistos del mismo checkpoint, antes de descubrir
nuevas partidas. Se conserva el script local anterior. Cada reintento espera
45 segundos y el checkpoint guarda el progreso sin repetir el lote al reiniciar.
Un HTTP 200 solicita captura asíncrona; no certifica persistencia. Mantener el
mismo lock y ruta de checkpoint al reanudar:

```sh
cd /data/projects/improved-train
umask 077
nohup flock -n .match-seeder.lock python3 -u /data/projects/improved-train-data-seeder-02/scripts/seed_matches.py \
  --base-url http://192.168.100.50:8082 --platform la1 \
  --target 1000 --delay 45 --state .seed-matches-8082.json \
  >> /home/dokker/.local/state/data-seeder-02/crawler.log 2>&1 < /dev/null &
```

Para importar el lote privado una sola vez, añadir
`--replay-file /home/dokker/.local/state/data-seeder-02/missing-checkpoint.json`.
El checkpoint existente elimina la necesidad de `--seed-match`. El lock rechaza
una segunda instancia; no iniciar otra mientras siga viva la actual. El log y
checkpoint contienen identificadores operativos y deben permanecer privados.
La cuota de persistencia 0 no elimina el objetivo finito de 1.000 del crawler;
para otra investigación cambiar el objetivo exige revisar su alcance autorizado.

## Cumplimiento y autorización

El PO confirmó el 2026-12-10 que la clave de 8082 está registrada y autorizada
para este uso privado y el objetivo actual de 1.000 partidas. Es una declaración
del titular, no una auditoría independiente del portal de Riot. No se tuvo acceso
al registro privado de la aplicación. No hay autorización de exposición pública.
Fuentes oficiales consultadas: [Portal](https://developer.riotgames.com/docs/portal),
[LoL](https://developer.riotgames.com/docs/lol),
[políticas generales](https://developer.riotgames.com/policies/general).
Se conservan la clave runtime, rate limiter y respuesta a 429; no se agregan
claves, aplicaciones ni procesos para eludir límites.

## Evidencia automatizada

Pruebas de opciones: 0, positivos incluidos valores superiores a 100, negativos,
valor predeterminado y protecciones de conexión/retención. Pruebas PostgreSQL en
DB efímera aislada: cuota 2 con concurrencia, idempotencia, ausencia de reservas
rechazadas, recuperación al pasar a 0, 105 admisiones sin límite, regreso a cuota
positiva y cancelación. Ninguna prueba utiliza Riot ni la base real. Las pruebas
existentes verifican persistencia de participantes, builds y timeline deduplicado.
