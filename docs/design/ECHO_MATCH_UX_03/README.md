# ECHO-MATCH-UX-03 — evidencia visual

Capturas del build de producción de `feature/echo-match-ux-03`, con diez participantes sintéticos e inventarios variados. La respuesta Match Detail se interceptó en Chromium; no se consultó Riot. Los sprites vienen del catálogo Data Dragon servido por la aplicación.

## Capturas

- [Escritorio — 1672×941](captures/match-detail-1672x941.png)
- [Móvil — 390×844](captures/match-detail-390x844.png)

## Validación responsive

Chromium validó 1672, 1440, 1366, 1024, 768 y 390 px. No hubo scroll horizontal ni solapamientos de identidad/KDA; diez participantes e inventarios se mantuvieron visibles; equipos paralelos sobre 900 px y apilados desde 900 px hacia abajo; controles revisados de al menos 44×44 px.

Comparación con el build desplegado de UX-02 usando el mismo fixture: el título del resumen subió 36 px a 1672 px y 12 px a 390 px. Una fila estándar pasó de 204 a 177 px en escritorio y de 199 a 177 px en móvil. El inventario quedó a 4 px del bloque de identidad en escritorio (antes 8 px) y móvil (antes 5.6 px).

La revisión se sirvió temporalmente desde `127.0.0.1:18085`; el preview compartido 8082 y los demás puertos no se modificaron.
