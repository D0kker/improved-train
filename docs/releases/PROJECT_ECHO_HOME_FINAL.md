# RELEASE-07 — Project Echo Home final

## Alcance y aislamiento

Rama `release/project-echo-home-final`, worktree
`/tmp/improved-train-project-echo-final`, basada en la candidata `b29f3f3`.
Conserva sus commits de i18n, relaciones e inventario y añade el Home aprobado
por el PO: referencia #135, componentes #136, shell #137, composición #138,
slots #139, tipografía/perfil/responsive/historial #141–#147 y ajuste KPI #148.
#140 corresponde a QA: no se afirma completar su matriz visual pendiente.

Los archivos frontend modificados se copiaron íntegros del checkout aprobado
y se compararon byte a byte. Se incluye Inter local y la imagen 1672×941.
Las rutas, datos reales, rango Solo/Dúo y acciones existentes se conservan.

Se incorpora exclusivamente el contrato opcional `roleBoundItemId`, parser y
transporte stateless necesarios para conservar las botas especiales (#133).
La API anterior sigue siendo compatible: el campo es opcional. No se añade
tráfico Riot ni se altera el cálculo de estadísticas.

Se excluyen cambios no confirmados de AGENTS, README, systemd, autostart,
overrides Compose/INFRA-02, persistencia, migración EF y snapshots. El worktree
de DynamoDB y todos los cambios originales permanecen intactos.

## Validación

- .NET: 132 pruebas unitarias y 35 de integración aprobadas; tres pruebas
  opt-in omitidas. Riot simulado.
- `npm audit --omit=dev`: cero vulnerabilidades.
- Frontend: 99 pruebas aprobadas y un archivo fallido
  (`tests/components.test.tsx`, agotamiento sin aserción concreta).
  Lint, type-check y build aprobados. El fallo bloquea el merge.
- Formato .NET: aprobado. Checks GitHub se verifican en el PR.
- `docker compose config --quiet` y `git diff --check`: aprobados.
- Aprobación visual: PO en conversación. No hay capturas ni medidas DOM
  nuevas de la versión final; las limitaciones están en `docs/design`.
- Revisión conocida: B/C son reservas silenciosas y el estilo del banner
  incluye una etiqueta CSS en español. No equivale a validar todos los
  estados preview/producción ni completar ES/EN/PT-BR para esa etiqueta.
- Estado: rama preparada para PR Draft; no fusionar mientras falle la suite.

## Rollback y operación

Esta integración no autoriza despliegue. Sandbox 8082 y producción 8081 no se
recrean. Si se fusiona con merge commit, revertir ese merge mediante un PR
con `git revert -m 1 <SHA_DEL_MERGE>` desde una rama nueva de main. No usar
reset ni force-push. Si posteriormente se autoriza desplegar, registrar antes
los IDs de imagen y conservarlos para rollback operativo separado.
