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
- Frontend: 109/109 pruebas, lint, type-check y build aprobados después de
  corregir el límite fijo de 12 Tabs del test de navegación del dashboard.
  El shell añade controles y el foco estaba en Relaciones al terminar ese
  límite. La comparación directa de nodos intentaba imprimir un árbol enorme;
  la aserción conserva identidad de foco con diagnóstico HTML conciso.
  No se modifican componentes, estilos, diseño, AWS ni DynamoDB.
- Formato .NET: aprobado. Checks GitHub se verifican en el PR.
- `docker compose config --quiet` y `git diff --check`: aprobados.
- Aprobación visual: PO en conversación. No hay capturas ni medidas DOM
  nuevas de la versión final; las limitaciones están en `docs/design`.
- Revisión conocida: B/C son reservas silenciosas y el estilo del banner
  incluye una etiqueta CSS en español. No equivale a validar todos los
  estados preview/producción ni completar ES/EN/PT-BR para esa etiqueta.
- Estado: [PR #149](https://github.com/D0kker/improved-train/pull/149) OPEN/Draft,
  sin conflictos al verificar. Commit funcional `a7c6045`.
  CI [48157892751](https://github.com/D0kker/improved-train/actions/runs/48157892751)
  corresponde a la validación anterior. El commit de corrección debe pasar
  todos los checks antes de ready/merge.
- Main permanece en `6b452208a3aa0ed9b8ea7a94fe51b7ca32cd50bb`.
  Sandbox y producción responden HTTP 200; no se recrearon contenedores.

## Rollback y operación

Esta integración no autoriza despliegue. Sandbox 8082 y producción 8081 no se
recrean. Si se fusiona con merge commit, revertir ese merge mediante un PR
con `git revert -m 1 <SHA_DEL_MERGE>` desde una rama nueva de main. No usar
reset ni force-push. Si posteriormente se autoriza desplegar, registrar antes
los IDs de imagen y conservarlos para rollback operativo separado.
