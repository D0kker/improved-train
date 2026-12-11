# Evidencia adicional

El formato global frontend detecta cambios previos fuera de esta historia:

- app/match/[matchId]/page.tsx
- app/player/[gameName]/[tagLine]/page.tsx
- src/competitive-sections.tsx
- src/coverage.ts
- src/design-system.tsx
- src/riot-id-search-form.tsx
- tests/design-system.test.tsx
- tests/frontend.test.ts
- tests/resource-protection.test.ts

Se verificó que no forman parte del diff y se conservaron. Los archivos
frontend modificados pasan Prettier; lint,152 pruebas,type-check,build pasan.
Los scripts SQL crean solo CTEs VALUES, nunca fixtures persistidas en producción.
Los snapshots internos y logs del preview viven fuera de Git, en
`/data/projects/echo-champion-items-02-artifacts`.
