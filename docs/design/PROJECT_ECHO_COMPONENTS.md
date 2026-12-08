# Project Echo — componentes reutilizables

La librería vive en apps/web/src/design-system.tsx y comparte los tokens de
apps/web/src/design-system.css. Las variantes Echo* son fachadas tipadas sobre
el sistema existente; no existe un segundo sistema visual.

## Componentes

| Componente | Uso |
| --- | --- |
| EchoButton | Acciones primary/secondary/ghost, loading y foco |
| EchoCard | Superficies default/elevated/highlighted |
| EchoBadge | Estados neutral/success/warning/error/info |
| EchoSearch | Búsqueda accesible de 320 px flexible |
| EchoSelect | Selector con label accesible |
| EchoAvatar | Player 96 px, champion 64 px y compact 44 px |
| EchoKpi | Métrica con cifra, etiqueta e icono opcional |
| EchoWinRate | Donut SVG acotado entre 0 y 100 |
| EchoMatchRow | Fila de historial de 58–60 px con CTA |
| EchoChampionRow | Campeón, partidas, porcentaje y barra de progreso |
| EchoTooltip | Texto contextual con role=tooltip |
| EchoSkeleton | Placeholder visual sin contenido ficticio |
| EchoErrorState | Estado seguro basado en StatusMessage |
| AdSlot | Reserva accesible sin red publicitaria real por defecto |

## Ejemplo

    <EchoMatchRow
      result={<EchoBadge variant="success">Victoria</EchoBadge>}
      champion={<EchoAvatar src={championUrl} alt="Jinx" size="champion" />}
      metadata="Solo/Dúo · 36 min"
      kda="3 / 10 / 14"
      items={<InventoryItems />}
      action={<EchoButton variant="ghost">Analizar</EchoButton>}
    />

## Reglas

- Usar los tokens --echo-*; no introducir colores o radios locales sin una
  justificación de la referencia aprobada.
- Mantener labels accesibles, foco visible y áreas táctiles de al menos 44 px.
- Pasar datos reales mediante props; los componentes no hacen llamadas de red.
- Mantener responsive: la fila de partida se reorganiza en dos líneas en
  móvil y no introduce scroll horizontal.
- La referencia visual es
  [project-echo-approved-home.webp](references/project-echo-approved-home.webp).
