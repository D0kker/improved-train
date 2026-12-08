# ECHO-HOME-04 — validación visual

Fecha: 2026-12-08
Historia: #138
Fuente de verdad: `docs/design/references/project-echo-approved-home.webp`
Dimensiones de referencia: 1672×941

## Cambios implementados

- El contenido del dashboard usa todo el ancho disponible después de la
  sidebar global de 86px, con adaptación a la sidebar de 64px en laptop.
- El perfil, rango, actualización y estado de partida comparten una tarjeta
  horizontal. El estado no ocupa un panel vertical independiente.
- El rendimiento se presenta como una banda compacta: donut a la izquierda y
  siete métricas con divisores en una fila.
- El anuncio inferior es un espacio reservado horizontal con borde cian y
  etiqueta neutra. No hay proveedor, creatividad real ni llamada externa.
- Historial y campeones usan un grid 2.08fr/1fr. Campeones se presentan como
  tres filas compactas con portrait, partidas, win rate y barra.
- Relaciones permanece después del bloque visual principal para conservar la
  navegación y la información existente sin desplazar la composición aprobada.

## Diferencias pendientes

La implementación usa datos reales, tipografía y assets disponibles en el
proyecto; por eso los nombres, campeones, rangos y fechas no coinciden con la
imagen de referencia. El bloque publicitario es deliberadamente neutro y no
reproduce la creatividad del screenshot.

No se pudieron generar las capturas solicitadas de 1672×941, 1366×768 y
390×844 en esta sesión: el entorno no contiene Chromium, Playwright ni
Puppeteer. No se declara aprobación pixel-perfect ni se mueve #138 a
Completado. La captura debe ejecutarse contra el sandbox publicado, con datos
de revisión, y compararse lado a lado antes de cerrar la historia.

## Validación automatizada

- Pruebas focales de dashboard, partida activa, componentes Echo y métricas:
  4/4.
- `npm run lint`: correcto.
- `npm run type-check`: correcto.
- `npm run build`: correcto.
- `git diff --check`: correcto.
- `docker compose config --quiet`: correcto.
- Health checks del sandbox: API y web healthy; web responde HTTP 200 en
  `http://192.168.100.50:8082`.
