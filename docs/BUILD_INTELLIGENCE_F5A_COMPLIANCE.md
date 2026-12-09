# F5A — cumplimiento y diseño preliminar

Revisión: 2026-12-09. Estado: **NO-GO para ingesta real y publicación**.
Esta matriz no constituye aprobación de Riot ni asesoramiento legal. Las
políticas pueden cambiar; verificar de nuevo antes de activar cualquier flujo.

Fuentes oficiales: [políticas generales](https://developer.riotgames.com/policies/general),
[política de League](https://developer.riotgames.com/docs/lol),
[políticas por juego](https://developer.riotgames.com/policies/game-specific) y
[portal y límites](https://developer.riotgames.com/docs/portal).

| Tema | Clasificación | Evaluación y evidencia pendiente |
| --- | --- | --- |
| Registro | Obligatorio | Registrar el producto y someter nuevas funciones a auditoría; falta comprobar el estado y alcance aprobados. |
| Licencia y clave | Condicionado | Una clave personal no permite consumo público; usar HTTPS y guardar la clave como secreto. Verificar el tipo y alcance concedidos. |
| Partidas terminadas | Ambiguo | Utilizar fuentes soportadas no equivale a autorización de almacenamiento y reutilización indefinidos; consultar alcance de la licencia. |
| Retención | Ambiguo | Las fuentes revisadas no establecen un plazo universal. Definir base legal, eliminación y retención autorizada; 30 días solo es configuración sintética. TTL no garantiza eliminación inmediata. |
| PUUID | Condicionado | Riot recomienda endpoints PUUID donde existan; sigue siendo identificador. Minimizar almacenamiento, acceso, exposición y logs; no identificar jugadores ocultos. |
| Timeline | Ambiguo | Evaluar necesidad, uso de partidas terminadas y retención; consultar a Riot sobre almacenamiento y derivados. |
| Runas, hechizos y objetos | Ambiguo | El acceso técnico no prueba permiso para conservar y publicar cada atributo; verificar alcance registrado. |
| Estadísticas agregadas | Condicionado | Evitar identificar jugadores ocultos y presentar inferencias como hechos; consultar límites de publicación y agregación. |
| Recomendaciones fuera de partida | Ambiguo | No asumir autorización: Riot exige preservar diversidad de decisiones y evitar ventajas injustas; someter el diseño específico a revisión. |
| Atribución | Obligatorio | Incluir el boilerplate oficial en un lugar visible; confirmar su presencia en la versión destinada a usuarios. |
| Publicidad | Condicionado | Producto registrado con estado Approved o Acknowledged y acceso gratuito; no colocar anuncios en propiedades de Riot. Verificar esquema específico. |
| Ventaja competitiva | Prohibido | Prohibidos ventajas injustas, información de juego no disponible que otorgue ventaja e identificación/análisis de jugadores deliberadamente ocultos. |

## Consultas propuestas a Riot

1. ¿Está autorizado almacenar snapshots de Match-V5 y timeline de todos los
   participantes de partidas terminadas para estadísticas históricas de builds?
2. ¿Qué retención, borrado, minimización y uso de PUUID requiere este producto?
3. ¿Puede publicar agregados por parche, campeón, rol y cola y bajo qué umbrales?
4. ¿Qué recomendaciones históricas fuera de partida son admisibles y cómo debe
   evitarse su uso durante partidas activas?
5. ¿El estado actual del registro y la modalidad de clave autorizan pruebas
   privadas, UAT, acceso público o publicidad para estas funciones?

## Diseño de flujo candidato

Tras consultar una partida terminada, validar región y matchId; comprobar si el
snapshot completo existe; obtener solo los datos ausentes y, si procede,
timeline; normalizar participantes, gameVersion y parche; persistir con
condiciones idempotentes; completar parciales y actualizar estadísticas con
segmentación exacta. El diseño requiere verificación de completitud por match,
control de trabajo concurrente y política de retención autorizada. No está
conectado al flujo de producción ni habilitado por esta revisión.

Compartir el limitador existente por clave y región entre todos los procesos o
establecer cuotas por instancia antes de activar; límites locales independientes
no garantizan el máximo común. Riot exige respetar Retry-After tras 429 y
distingue límites de aplicación, método y servicio. Controlar timeout,
concurrencia, deduplicación y fallos parciales con fixtures antes de habilitar.

## Costos y dependencias

F4B.4 no midió escrituras reales. La fixture local de F4A.1 estima 121 WRU,
1 RRU eventual y 44.157 bytes por partida de 10 participantes y 100 eventos;
no es una medición AWS ni un límite de gasto. El objetivo de $5/mes no garantiza
un máximo. Faltan medición AWS, límites operativos aprobados, identidad runtime,
revisión #114 y autorización expresa del PO. Mantener apagadas persistencia,
ingesta, backfill, API pública y recomendaciones hasta verificar sus guardas.
