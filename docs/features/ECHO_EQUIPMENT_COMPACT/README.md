# Equipment compacto

Se simplifica la presentación de Objetos y equipamiento en Champion Insights.
La rama parte de `8c9188e464771853c5f1151bb19940509520bf2d`, última revisión
publicada con la cabecera compacta de runas de #164. `main` y 8080 conservan
`aa03447`. El nuevo Draft PR hacia main incluye aquella mejora como dependencia;
este commit no modifica habilidades, runas ni enfrentamientos.

Se retiran descripciones, contadores de cobertura, nota de Core Build y texto
secundario de mejoras de botas. Las claves de traducción sin consumidores se
retiran en ES/EN/PT-BR. Los mensajes de error, catálogo ausente, carga y ausencia
de datos permanecen. Contratos, clasificación, frecuencias y Win Rate no cambian.
No hay dependencias nuevas, cambios de backend, base de datos ni crawler.

CSS limita el ajuste a Equipment: títulos separados 12 px del contenido,
separadores existentes, iconos de 48 px, dos combinaciones iniciales, fila
Botas/Trinkets con igual altura desktop, Core Build de tres columnas y cinco
situacionales cuando hay espacio. Se conservan los breakpoints existentes.

## Preview de worker-1

<http://192.168.100.50:18143/champions/99?role=UTILITY&patch=16.24&queueId=420>

Servidor Next standalone independiente, escuchando únicamente en la IP LAN
192.168.100.50:18143. Assets estáticos y public copiados al standalone. Rewrites
construidos con `API_BASE_URL=http://192.168.100.50:8080`; no hay secretos nuevos.
8080 y el preview anterior en 18142 permanecen intactos. Logs y runtime fuera de
Git en `/data/projects/echo-equipment-validation/`.

## Validación

- Lint, type-check, 164 pruebas frontend, build Next, Compose config y
  `git diff --check`: aprobados.
- Prettier de todos los archivos editados: aprobado. `npm run format:check`
  global señala los mismos nueve archivos preexistentes de la entrega anterior;
  no se reformatean secciones ajenas.
- Chromium valida 1920×1080, 1672×941, 1440×900, 1366×768, 1024×768,
  768×1024, 390×844 y 360×800 en ES, EN y PT-BR (24 combinaciones).
- Sin overflow ni solapamientos. Igual altura/alineación de accesorios desktop,
  distribución 2/2/3/5 según ancho, mint original, iconos 48×48 y separaciones
  de 12 px verificadas con DOM. Las pruebas existentes de errores y ausencia
  de timeline siguen pasando.
- Comparación ES de ocho viewports: métricas de objetos y texto de cabeceras de
  runas idénticos antes/después. Equipment pasa de 1145,6 a 870,4 px en desktop
  1440 y de 2661,2 a 2036,8 px en móvil 390 con la muestra Lux validada.
- Los datos reales se consultan una vez por ejecución y se reutilizan en memoria
  entre viewports; no se guarda el payload API ni se consulta Riot.

| Capturas          | Antes                                      | Después                                   |
| ----------------- | ------------------------------------------ | ----------------------------------------- |
| Equipment desktop | [1440](captures/before/equipment-1440.png) | [1440](captures/after/equipment-1440.png) |
| Equipment móvil   | [390](captures/before/equipment-390.png)   | [390](captures/after/equipment-390.png)   |
| Página desktop    | [1440](captures/before/page-1440.png)      | [1440](captures/after/page-1440.png)      |
| Página móvil      | [390](captures/before/page-390.png)        | [390](captures/after/page-390.png)        |

El antes usa 18142 (`8c9188e`) y el después usa 18143; estadísticas reales de
Lux del proxy 8080. Las medidas DOM completas están en [results.json](results.json).

```sh
ITEMS_PREVIEW=http://192.168.100.50:18143 \
PLAYWRIGHT_MODULE=/ruta/a/playwright/index.mjs \
node scripts/champion-insights/capture-equipment-compact.mjs /ruta/a/evidencia
```

Para capturar la revisión anterior, establecer `ITEMS_BASELINE=1` y puerto 18142.
Playwright es una herramienta externa de validación, no una dependencia nueva.
