# ECHO-MATCH-UX-04 — compactación estructural y alineación

Capturas Chromium del preview sandbox 8082 con la imagen de la rama `feature/echo-match-ux-04`, revisión `75cd5058b46df063d6f38d03d855935257c94958`. Match-V5 fue interceptado con una fixture de diez participantes, identidades Unicode/largas, siete y ocho slots, cobertura parcial y un disclosure expandido. El catálogo/sprites proceden de Data Dragon servido por el sandbox existente. No se consultó Riot ni se usan estas capturas como evidencia de una partida real.

## Capturas

- [Desktop — 1672×941](captures/match-detail-1672x941.png)
- [Mobile — 390×844](captures/match-detail-390x844.png)

Las dos capturas incluyen un tooltip y evidencia histórica expandida. En la captura móvil el objeto de botas adicional cabe en el inventario; el inventario de ocho slots envuelve el último objeto sin desbordarse.

## Medidas Playwright

Se comparó el primer bloque útil del dashboard de jugador de Home contra el título del resumen de Match Detail. El endpoint del perfil se interceptó con un error offline únicamente para evitar datos personales; la estructura del shell y las coordenadas permanecen reales.

| Viewport | Home Y antes/después | Match título Y antes → después | Diferencia después | Fila promedio antes → después | Layout de equipos |
| -------- | -------------------: | -----------------------------: | -----------------: | ----------------------------: | ----------------- |
| 1672×941 |           87 / 87 px |                    145 → 92 px |              +5 px |                  181 → 137 px | 2 columnas        |
| 1440×900 |           87 / 87 px |                    145 → 92 px |              +5 px |                  181 → 137 px | 1 columna         |
| 1366×768 |           87 / 87 px |                    145 → 92 px |              +5 px |                  181 → 137 px | 1 columna         |
| 1024×768 |           87 / 87 px |                    135 → 92 px |              +5 px |                  182 → 137 px | 1 columna         |
| 768×1024 |           87 / 87 px |                    129 → 92 px |              +5 px |                  181 → 183 px | 1 columna         |
| 390×844  |           77 / 77 px |                    110 → 69 px |              −8 px |                  189 → 194 px | 1 columna         |

UX-03 dejaba una fila separada para el enlace de retorno y añadía el gap del grid antes del resumen: la diferencia del título frente a Home era de 33–58 px. UX-04 integra retorno, título y estado de cobertura en el mismo encabezado; el contenido comienza a 24 px del header en escritorio, 20 px en tablet y 16 px en móvil.

En 1672/1440/1366/1024 px, identidad, inventario y KDA comparten fila con separación medida de 8 px entre grupos; el inventario conserva slots táctiles de 44 px. En 768/390 px, identidad y KDA quedan arriba y el inventario debajo, con gap vertical promedio de 4 px y 5.6 px respectivamente. Las filas de esas resoluciones conservan además el disclosure histórico de 45 px; el nombre largo y el inventario de ocho slots elevan las filas que los contienen.

La causa de las filas de inventario artificialmente altas era el selector `.analysis-team li`, que aplicaba el grid, padding y bordes de participante también a los `<li>` internos de `MatchInventory`. UX-04 limita el estilo a `.analysis-team > ol > li`.

## Resultado responsive y accesibilidad

Chromium validó las seis resoluciones indicadas: diez participantes, diez inventarios diferenciados, diez KDA, cinco roles, enlaces de perfil, siete/ocho slots, sin scroll horizontal ni solapamientos. Los equipos se muestran en paralelo únicamente a 1672 px. Targets interactivos mínimos medidos: 44×44 px. Teclado expandió los disclosures y cerró tooltips con Escape; los tooltips abrieron por foco, hover y toque.
