# ECHO-HOME-FIX — Evidencia visual

Chromium de Playwright 1.64.1 contra el preview construido en 8083, después
de reconstruir la versión final; sin inyección de CSS. Fixture sintético de
rango Gran Maestro/1391 LP con el nombre proporcionado para QA, no datos reales
de la cuenta. `/api/v1/**` y `/api/assets/**` interceptados: sin peticiones Riot.

| Viewport | Captura | Altura del encabezado |
|---|---|---:|
| 1672×941 | [PNG](home-1672x941.png) | 152 px |
| 1440×900 | [PNG](home-1440x900.png) | 154 px |
| 1366×768 | [PNG](home-1366x768.png) | 268 px |
| 1024×768 | [PNG](home-1024x768.png) | 277 px |
| 768×1024 | [PNG](home-768x1024.png) | 300 px |
| 390×844 | [PNG](home-390x844.png) | 468 px |
| Reflow 200% aproximado | [PNG](home-zoom-200.png) | 403 px |

[Estado activo 1366×768](home-active-1366x768.png) con datos simulados.

Las [mediciones DOM](layout-metrics.json) verifican que los grupos permanezcan
dentro del encabezado, que actualización/fecha y sesión/metadatos no se
solapen, que los textos de identidad/rango no estén recortados y que el ancho
de la página coincida con el viewport. Sin errores JavaScript. También se
verifica nombre largo sin scroll horizontal, foco y activación por Enter del
reintento, 403 restringido, 500 error y enlace de partida activa.

El caso de 200% simula reflow mediante viewport efectivo de 683×384 para una
pantalla de 1366×768. No equivale a una medición manual del zoom nativo de
cada navegador; esa revisión asistiva queda disponible para el PO.

Para repetir, instalar Playwright 1.64.1 en un directorio temporal y ejecutar
`capture.cjs` con `NODE_PATH` apuntando a ese node_modules y Chromium
compatible instalado. Opciones: `ECHO_PREVIEW_URL` (por defecto localhost:8083)
y `ECHO_EVIDENCE_DIR` (por defecto este directorio). Con la imagen aislada:

```sh
docker run --rm --network host --ipc=host \
  -v /ruta/playwright-temporal/node_modules:/tools/node_modules:ro \
  -v "$PWD/docs/releases/echo-home-fix-captures:/evidence" \
  -e NODE_PATH=/tools/node_modules \
  mcr.microsoft.com/playwright:v1.64.1-noble node /evidence/capture.cjs
```

No se necesita clave Riot para esta prueba visual. El resultado real de la
cuenta sigue pendiente por 403 de Account-V1, descrito en el informe principal.
