# ECHO-MATCH-REDESIGN-01 — Evidencia visual

Capturas de viewport de la vista Match Detail publicada temporalmente en el
sandbox 8082. Se generaron con Chromium de Playwright 1.64.1 y un fixture
sintético; las rutas `/api/v1/**` y `/api/assets/**` se interceptaron en el
navegador. No hubo llamadas a Riot ni se usaron identidades reales.

| Viewport | Captura | Resumen DOM | Equipos |
|---|---|---:|---|
| 1672 × 941 | [PNG](match-detail-1672x941.png) | 1506 × 159 px | 745 px + 745 px |
| 1366 × 768 | [PNG](match-detail-1366x768.png) | 1212 × 159 px | 598 px + 598 px |
| 1024 × 768 | [PNG](match-detail-1024x768.png) | 909 × 159 px | 446 px + 446 px |
| 768 × 1024 | [PNG](match-detail-768x1024.png) | 656 × 236 px | Una columna |
| 390 × 844 | [PNG](match-detail-390x844.png) | 358 × 243 px | Una columna |

En los cinco tamaños `documentElement.scrollWidth` y `body.scrollWidth` fueron
iguales al viewport, sin overflow horizontal. No se registraron errores de
JavaScript. Las dimensiones completas medidas están en
[`layout-metrics.json`](layout-metrics.json). Las capturas representan el
viewport, no la página completa.
