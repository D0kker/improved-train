# Project Echo — sistema de espacios publicitarios (#139)

Implementación de preview en el dashboard, sin proveedor, SDK, scripts de
terceros, enlaces comerciales ni cambios de backend.

## Contrato reutilizable

`AdSlot` en `apps/web/src/design-system.tsx` conserva las variantes existentes
y acepta `placement` (`leaderboard`, `in-feed`, `rectangle`), `enabled`,
`reserve`, `reservedHeight` y `className`. Por defecto no renderiza nada.
`reserve` mantiene una reserva silenciosa y accesible para evitar CLS; solo
`enabled` muestra la etiqueta neutra del slot. La feature flag publicitaria
continúa bloqueada en producción mediante `isAdSlotEnabled`.

## Ubicaciones

| Slot | Ubicación | Reserva | Regla responsive |
| --- | --- | ---: | --- |
| A `leaderboard` | después de KPIs y antes del grid de historial/campeones | 90px | Siempre visible; hasta 970px en desktop, 728px en laptop, 320px/100px en móvil |
| B `in-feed` | después de todas las filas y la acción de cargar más | 180px | Visible por debajo de 1440px; 100px en móvil |
| C `rectangle` | debajo de Campeones más jugados, dentro de la columna derecha | 300×250 | Visible solo desde 1440px |

Así se muestra A+C en desktop y A+B en laptop, tablet y móvil. B nunca se
inserta entre partidas y C no comparte ni fuerza el ancho de la tarjeta de
campeones. En el sandbox los `reserved` conservan el espacio del mockup; no
representan una creatividad ni una marca real.

## Validación y límites

- El DOM de los slots es estable entre servidor y cliente; la visibilidad por
  viewport se resuelve con CSS, no con `window` durante el render.
- No se coloca publicidad dentro del perfil, la banda KPI ni entre filas.
- Deben revisarse visualmente 1672×941, 1366×768, 1024×768, 768×1024,
  390×844 y 360×800 cuando haya un navegador compatible disponible.
- La sesión actual no tiene Chromium/Playwright utilizable en Ubuntu 26.04;
  por eso la evidencia de esta entrega es estática, de tests y del sandbox,
  no una aprobación visual final.
