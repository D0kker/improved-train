# Cabecera compacta de Mejores runas

Cambio frontend sobre `feature/echo-champion-abilities-runes`, revisión
`aa034470aa4defec8f8a75f8a27107cdf393329b` del Draft PR #164, todavía abierto.
8080 sirve esa revisión; no se modifica ese entorno.

Las tres tarjetas presentan Win Rate mint y puntaje estadístico dorado en la
cabecera; el pie contiene partidas, victorias y derrotas. Grid conserva tres
columnas desde 1150px y cada tarjeta usa su ancho como container query: hasta
360px interiores, las métricas pasan a una segunda fila de la cabecera.
Los porcentajes conservan los valores y el formato localizado previos.
Matchups conserva su componente Metrics y presentación; Equipment no cambia.

Preview independiente: <http://192.168.100.50:18142/champions/99?role=UTILITY&patch=16.24&queueId=420>.
Solo la web nueva escucha en 18142; reutiliza las lecturas del proxy de 8080.
No se reinician API, bases de datos ni crawler, ni se alteran checkpoints.

## Evidencia

- `npm run lint`, `npm run type-check`, `npm test` (161/161),
  `npm run build` y `git diff --check`: aprobados.
- `npm run format:check`: detecta nueve archivos preexistentes ajenos al cambio.
  Los cuatro archivos frontend modificados pasan Prettier. No se amplía el
  alcance para reformatear otras secciones.
- Chromium: ocho viewports requeridos, sin overflow, tres tarjetas alineadas en
  desktop, porcentajes únicos por cabecera, ningún porcentaje en el pie,
  tooltips con teclado/puntero/toque y fallback ante catálogo 503.
- Capturas Lux desktop 1440×900 y móvil 390×844: [antes](captures/before/desktop.png),
  [después](captures/after/desktop.png), [móvil antes](captures/before/mobile.png),
  [móvil después](captures/after/mobile.png).

Reproducción con Playwright instalado fuera de las dependencias de producción:

```sh
LOADOUT_PREVIEW=http://192.168.100.50:18142 \
PLAYWRIGHT_MODULE=/ruta/a/playwright/index.mjs \
node scripts/champion-insights/capture-loadout.mjs /ruta/a/evidencia
```

Usar `LOADOUT_BASELINE=1` al capturar la revisión anterior.
