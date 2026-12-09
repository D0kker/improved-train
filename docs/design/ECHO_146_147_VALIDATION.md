# ECHO #146 + #147 — encabezado y banda KPI

Fecha: 2026-12-08
Rama/worktree: `release/release-07-rc` / `/data/projects/improved-train`
Sandbox: `http://192.168.100.50:8082`
Referencia: `docs/design/references/project-echo-approved-home.webp` (1672×941)

## Implementación compartida

- #146 y #147 usan la misma tarjeta `player-identity-card`; no hay dos
  encabezados paralelos.
- Desktop: altura CSS objetivo 116px, padding horizontal 24px, avatar 92px,
  emblema 64px, separadores verticales y tres grupos de ancho flexible.
- Rango conserva selector Solo/Dúo, división y LP; actualización conserva
  botón, fecha y estados de carga/error; la partida usa badge/CTA compacto.
- La banda KPI conserva una tarjeta horizontal de 130px, donut a la izquierda
  y siete celdas con iconos SVG semánticos de 24px y divisores.
- Iconos reutilizables: `EchoIcon` en `apps/web/src/design-system.tsx`,
  conectado a `StatCard`; no se usan emojis ni assets externos.
- Tablet reorganiza el encabezado en dos filas y la banda permite más altura;
  móvil apila grupos y mantiene targets accesibles sin scroll horizontal.

## Validación automatizada

- 7 pruebas focales: correctas.
- `npm run lint`: correcto.
- `npm run type-check`: correcto.
- `npm run build`: correcto.
- `git diff --check`: correcto.
- `docker compose config --quiet`: correcto.

## Capturas pendientes

No se generaron capturas en esta sesión porque el entorno Linux disponible no
incluye un navegador compatible. La instalación aislada de Playwright no pudo
descargar Chromium/Firefox por incompatibilidad con Ubuntu 26.04. No se
declara validación visual completa ni se marcan #146/#147 como completadas.

### Procedimiento reproducible en Windows

1. Instalar Node.js 20+ y Docker Desktop, clonar el repositorio y conservar
   la rama `release/release-07-rc`.
2. En PowerShell, desde el repositorio, ejecutar `npm ci` dentro de
   `apps/web` y `npx playwright install chromium` en una instalación de QA
   aislada (no añadir Playwright a dependencias de producción).
3. Levantar/revisar el sandbox en `http://192.168.100.50:8082`.
4. Capturar el perfil con viewport `1672x941`, `1366x768`, `1024x768`,
   `768x1024` y `390x844`; comprobar también `document.documentElement.scrollWidth`
   contra `clientWidth`.
5. Medir `.player-identity-card`, `.competitive-performance`,
   `.competitive-performance-metrics .ui-stat-card` y verificar que existan
   siete `.ui-stat-card__icon svg`.
