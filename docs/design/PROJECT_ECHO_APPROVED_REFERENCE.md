# Project Echo — referencia visual aprobada

Estado: referencia congelada para #135–#137
Fecha de validación: 2026-12-08
Fuente versionada: [project-echo-approved-home.webp](references/project-echo-approved-home.webp)
Origen de aprobación: comentario del PO en [#135](https://github.com/D0kker/improved-train/issues/135#issuecomment-7526568922)
Resolución de la referencia: 1672 × 941 px

## Fuente de verdad

La imagen versionada en este repositorio es la única referencia visual para la
composición de Project Echo. El wireframe anterior de #123 no sustituye esta
imagen. Las decisiones de implementación deben preservar la jerarquía,
las proporciones y el contraste de esta referencia; no se deben crear
alternativas creativas sin una nueva aprobación.

La captura muestra contenido de ejemplo de 'd0kker#LAN'. Ese contenido sirve
para validar densidad y jerarquía, pero no autoriza hardcodear métricas,
anuncios, builds, campeones ni datos Riot en runtime.

## Geometría observada

Las coordenadas son aproximadas y se expresan sobre la imagen de 1672 × 941.
Se tolera el redondeo de fuentes y renderizado, con objetivo de desviación
máxima de 8 px en bloques principales y 4 px en controles repetidos.

| Elemento | Coordenadas/tamaño observado | Regla reproducible |
| --- | --- | --- |
| Header | y=0..62, alto 62 px | Fondo canvas, borde inferior sutil; contenido alineado al centro |
| Marca | x=24, logo 44×44 px; texto desde x=104 | Logo E cian; PROJECT ECHO blanco, peso 700 |
| Búsqueda | x≈1049, w≈322, h=42 | Control accesible, flexible en laptop, sin segunda navbar |
| Idioma | x≈1408, w≈158, h=42 | Select visible, radio 12 px |
| Avatar de usuario | x≈1602, 44×44 px | Foco visible y nombre accesible |
| Sidebar | x=0..86, desde y=62 | Icon-only, fondo más oscuro, botones 48×48 px |
| Contenido | x≈113..1652, gutter 24 px | Margen izquierdo reservado para sidebar; ancho fluido |
| Perfil | x≈113, y≈86, w≈1539, h≈116 | Card horizontal, radio 16 px, avatar 96 px |
| KPIs | y≈224, h≈130 | Win rate a la izquierda; siete métricas separadas por divisores |
| Banner | y≈378, h≈118 | Slot publicitario reservado; contenido comercial solo si se autoriza |
| Historial | x≈113, y≈520, w≈1025, h≈375 | Cinco filas, header 58 px, fila ≈58 px |
| Campeones | x≈1160, y≈520, w≈492, h≈375 | Tres filas, retrato 64 px, barra de progreso 6 px |
| Separación | 20–24 px entre bloques | Mantener ritmo vertical constante |

## Correspondencia visual

| Referencia | Componente/código | Token o regla |
| --- | --- | --- |
| Header y marca | SiteHeader | canvas, borde, foco y tipografía semánticos |
| Sidebar | navegación del shell | ancho 86 px desktop; drawer en móvil |
| Cards | Card / superficies del design system | radio 16 px, borde 1 px, superficie navy |
| Acciones | Button / enlaces | área táctil mínima 44 px |
| KPIs | bloques de dashboard existentes | cifra 26 px, label 14 px, divisor vertical |
| Historial | filas de partidas e inventario | fila 58–60 px; objetos 28 px; gap 4 px |
| Campeones | tarjetas/lista de campeones | retrato 64 px; barra 6 px |
| Publicidad | AdSlot | reserva accesible, sin SDK ni anuncio real por defecto |

## Responsive

- 1648×941: composición de referencia; sidebar de 86 px y dos columnas
  inferiores con proporción aproximada 2.08:1.
- 1440×900 y 1366×768: conservar perfil, KPIs y dos columnas; reducir
  gutters y hacer flexible la búsqueda sin overflow horizontal.
- 768×1024: sidebar reducida, historial y campeones apilados o reorganizados
  según el espacio; todos los controles siguen siendo accesibles.
- 390×844: header compacto, drawer, una columna y filas de historial en dos
  líneas; no usar scroll horizontal para contenido esencial.

## Checklist de fidelidad

- [ ] No aparece una segunda barra de navegación textual.
- [ ] El header mide aproximadamente 62 px en desktop.
- [ ] La sidebar es icon-only, con tooltips/labels accesibles y hit areas de
  al menos 44 px.
- [ ] El perfil es horizontal y no se convierte en una card vertical gigante.
- [ ] Los KPIs mantienen divisores y jerarquía; no se inventan métricas.
- [ ] El banner conserva proporción y etiqueta de publicidad sin activar una
  red publicitaria real.
- [ ] Historial y campeones comparten la misma línea base y separación.
- [ ] El estado de partida activa no aparece como panel vacío en esta pantalla.
- [ ] ES/EN/PT-BR, foco de teclado y estados de carga/vacío/error se conservan.
- [ ] No hay overflow horizontal en 1366, 1024, 768 ni 390 px.

## Límite de validación

Este documento congela la referencia y el contrato geométrico. La comparación
pixel-perfect de capturas en 1648×941, 1366×768, 1440×900, 768×1024 y 390×844
pertenece a las historias de implementación #136 y #137; no se declara aquí
como validada porque requiere ejecutar el navegador de pruebas.
