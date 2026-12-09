# Echo UI v1

Guía visual compartida para PROJECT ECHO. La implementación canónica vive en
[`apps/web/src/design-system.css`](../../apps/web/src/design-system.css) y
[`apps/web/src/design-system.tsx`](../../apps/web/src/design-system.tsx).

## Principios

- Analítica, gaming premium, sobria y rápida; el contenido explica el estado.
- Pocas superficies y jerarquía clara: no usar neón, glow o tarjetas gigantes como decoración.
- Los datos, errores y estados siempre tienen texto; el color nunca es la única señal.
- La UI debe funcionar con teclado, texto largo, ES/EN/PT-BR y sin scroll horizontal a 390 px.

## Tokens

| Familia | Tokens canónicos |
| --- | --- |
| Canvas/superficies | `--echo-ink-950` / `900` / `850` / `800` |
| Texto | `--echo-text`, `--echo-text-muted`, `--echo-text-subtle` |
| Acentos | `--echo-cyan`, `--echo-mint`, `--echo-gold`, `--echo-violet` |
| Estados | `--echo-success`, `--echo-warning`, `--echo-danger`, `--echo-info` |
| Espaciado | `--echo-space-1` a `16`, base 4 px |
| Tipografía | `--echo-font-body`, `--echo-font-display`, tamaños `xs` a `2xl` |
| Forma | `--echo-radius-*`, `--echo-border-width`, `--echo-shadow-*` |

Valores objetivo: body 14/21 px, texto secundario 12/18 px, título de página
24/30 px, controles de 44 px mínimo, radios de 8 px para inputs y 12 px para
cards. El stack tipográfico es local para evitar una dependencia externa.

## Componentes

`Button`, `Card`, `Badge`, `StatCard`, `StatusMessage`, `SectionHeader`,
`LoadingState`, `EmptyState`, `Divider`, `Container` y `AdSlot` son
presentacionales: reciben contenido por props y no consultan API ni contienen
identidad de jugadores.

`AdSlot` admite `leaderboard`, `rail`, `inline` y `mobile`, y expone los
placements `leaderboard`, `in-feed` y `rectangle` para el sistema publicitario.
Por defecto no renderiza nada. En preview puede habilitarse explícitamente; en
producción no se muestran anunciantes ni placeholders. `reserve` permite
conservar el espacio sin exponer contenido cuando una página tenga una política
de reserva activa.

## Responsive y accesibilidad

- Desktop: max-width 1600 px, gutters 24 px y rail de 300×600 px solo si no comprime el contenido útil.
- Tablet: sidebar de 64 px y gutters 16 px; el rail pasa a slot horizontal.
- Mobile: drawer, gutters 12 px, controles de 44 px y slot máximo de 320×100 px no sticky.
- Foco visible de 2–3 px, estados con texto y borde además de color, `prefers-reduced-motion` y contenido con `overflow-wrap`.
- Contraste: validar combinaciones efectivas de texto, estados, controles y foco antes de declarar conformidad. Esta guía no certifica WCAG integral.

## Do / don't

| Do | Don't |
| --- | --- |
| Reutilizar tokens y componentes semánticos. | Repetir hexadecimales o crear variantes casi idénticas. |
| Mantener una alternativa textual para iconos y estados. | Ocultar métricas esenciales solo por responsive. |
| Reservar publicidad de forma explícita y reversible. | Integrar SDK, inventar anunciantes o bloquear resultados. |
| Probar estados loading, empty, error y cobertura parcial. | Añadir métricas o datos no presentes en el contrato. |

La galería `/design-system` usa datos ficticios y solo está disponible mediante
su guard de desarrollo/feature flag.
