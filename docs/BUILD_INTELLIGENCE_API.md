# API histórica de Build Intelligence

Estado: contrato interno preparado para integración, deshabilitado por defecto.

## Contrato

La superficie inicial usa una sola ruta parametrizada para evitar endpoints
redundantes por cada dimensión:

```text
GET /api/v1/builds/champions/{championId}
```

La vista se selecciona con `view=summary|items|runes|summoner-spells|purchase-order`.
También existe `GET /api/v1/builds/patches` para el selector de versiones. No se
expone un catálogo de campeones porque todavía no hay una fuente de catálogo
aprobada y la implementación no debe resolverlo mediante `Scan`.

Filtros admitidos: `patch`, `role`, `queueId`, `minimumSampleSize`, `limit` y
`cursor`. `limit` está limitado por configuración (50 por defecto) y la consulta
usa `Query` sobre `by-build-dimension`; no se mezclan parches si `patch` no
coincide con la versión efectiva.

El contrato OpenAPI se genera en Development en `/openapi/v1.json`. Los nombres
de operación son `GetHistoricalBuildsByChampion` y `GetHistoricalBuildPatches`.

Ejemplo sintético de respuesta:

```json
{
  "requestedPatch": "16.1",
  "effectivePatch": "16.1",
  "includedGameVersions": ["16.1.1", "16.1.2"],
  "updatedAt": "2026-12-08T18:00:00Z",
  "analyzedFrom": "2026-12-01T00:00:00Z",
  "analyzedTo": "2026-12-08T17:00:00Z",
  "sampleSize": 184,
  "wins": 96,
  "observedWinRate": 0.5217,
  "wilsonLower95": 0.4500,
  "wilsonUpper95": 0.5928,
  "coverage": {
    "completeTimelines": 176,
    "incompleteTimelines": 8,
    "quality": "complete-with-partials"
  },
  "isFallback": false,
  "source": "synthetic-fixture",
  "view": "items",
  "observedFrequency": {
    "1001": 0.82,
    "3089": 0.47
  },
  "nextCursor": null
}
```

`isFallback` solo puede ser verdadero cuando una futura política de fallback sea
aprobada y explicitamente devuelva el parche usado. En esta fase no hay fallback
silencioso y el proveedor de versiones es una abstracción sin llamadas a Riot.
Las respuestas no contienen PUUIDs, nombres, tags ni registros individuales.

## Estados para Echo UI

El consumidor debe distinguir al menos:

- `Loading`: solicitud en curso.
- `No data`: respuesta vacía para la segmentación exacta.
- `Insufficient sample`: `sampleSize` menor que `minimumSampleSize`; no mostrar
  una conclusión estadística.
- `Incomplete timeline`: `coverage.incompleteTimelines` es mayor que cero.
- `Previous patch`: `requestedPatch` difiere de `effectivePatch` y la respuesta
  indica explícitamente el parche efectivo.
- `Explicit fallback`: `isFallback=true`; actualmente no se produce.
- `Temporary error`: `503`/timeout, con reintento limitado del consumidor.
- `Disabled`: `404` con `code=historical_builds_disabled`; es el comportamiento
  esperado mientras #114 siga bloqueando la activación.

La API es descriptiva. No devuelve recomendaciones, órdenes prescriptivas ni
datos de partidas activas.

## Caché y seguridad

La clave incluye versión de contrato, parche efectivo, campeón, rol, cola,
umbral, vista, límite y cursor. La caché en memoria tiene TTL configurable y
coalescea solicitudes idénticas para evitar cache stampede. La invalidación por
cambio de parche se obtiene de la propia clave; no se comparte una entrada entre
parches.

La API no registra cuerpos, PUUIDs, secretos ni credenciales. Está deshabilitada
por configuración y el repositorio DynamoDB continúa deshabilitado por defecto.
Los tests usan únicamente fixtures sintéticos y host de integración aislado.
