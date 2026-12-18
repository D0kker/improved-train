# ECHO-CHAMPION-ABILITIES-RUNES-01

Champion Insights añade una fila P/Q/W/E/R en la cabecera y muestra las
configuraciones de runas con imágenes, nombres y tooltips. Las configuraciones
y métricas siguen llegando del endpoint histórico de Champion Insights.
Items & Equipment, Matchups y la cobertura mantienen sus contratos.

## Catálogos

- [Versiones oficiales de Data Dragon](https://ddragon.leagueoflegends.com/api/versions.json)
  proporciona la primera revisión completa del mismo parche de la ficha. Por
  ejemplo, `16.24` selecciona `16.24.1`. Se omite el catálogo si la ficha no
  tiene parche o si la lista oficial no contiene una revisión correspondiente.
- El catálogo localizado `champion.json` vincula `key` (ID numérico de Echo) con
  `id` (ID de Data Dragon). Por ejemplo, Wukong usa `MonkeyKing`. El manifiesto
  individual entrega pasiva y cuatro habilidades por orden. Las imágenes
  respetan `image.group` e `image.full`. Se usa `description` como texto, y el
  enfriamiento base se muestra cuando el arreglo coincide con el número de
  rangos y contiene valores positivos. El costo se omite porque su unidad y
  validez dependen del campeón. Se omiten valores dinámicos de `tooltip`.
- [Runas oficiales de Data Dragon](https://ddragon.leagueoflegends.com/cdn/16.24.1/data/es_MX/runesReforged.json)
  resuelve nombres, imágenes y descripciones. Las selecciones se intersecan
  con los slots de las ramas observadas. La runa clave aparece una sola vez
  y los fragmentos conservan su orden. El catálogo no describe las ramas,
  cuyos tooltips identifican el nombre y su papel primario o secundario.
- Los fragmentos se tomaron de los datos del cliente de Riot, archivados en
  [CommunityDragon 16.24](https://raw.communitydragon.org/16.24/plugins/rcp-be-lol-game-data/global/es_mx/v1/perks.json)
  y [15.21](https://raw.communitydragon.org/15.21/plugins/rcp-be-lol-game-data/global/es_mx/v1/perks.json).
  El mapeo cubre los parches presentes en el preview: 16.13, 16.16, 16.17,
  16.19–16.24 y 15.21. Se compararon los datos en ES/EN/PT-BR para cada uno.
  En 15.21 cambian los valores de velocidad de movimiento y tenacidad.
  Las imágenes se sirven desde la CDN oficial de Riot. Ante un ID o parche
  aún sin mapeo se muestra un marcador con el identificador en el tooltip.

Las rutas Next.js son same-origin y separan el catálogo compartido de runas
del detalle por campeón. El caché se indexa por URL oficial, que incluye
versión e idioma donde corresponde. Los PNG globales de runas y fragmentos se
comparten por ruta. El proxy solo utiliza el host de Data Dragon con rutas
validadas, rechaza redirecciones y exige `image/png`. React renderiza las
descripciones como texto. Los catálogos e imágenes ausentes degradan a un
marcador neutro y los datos históricos se cargan por separado.

## Preview y validación

[Champion Insights en el preview LAN](http://192.168.100.50:18141/champions/45?role=MIDDLE&patch=16.24&queueId=420&region=la1).
El preview deja pasar únicamente GET a Tier List y Champion Insights de la API
de 8082. Las pruebas frontend se ejecutan con HTTP simulado. El script
`scripts/champion-insights/capture-loadout.mjs` comprueba las seis resoluciones
Echo, la navegación por teclado, Escape, el toque y el fallo del catálogo.

Validación aprobada con 158 pruebas frontend, lint, tipos, build local y
build Docker. Chromium aprobó los seis tamaños. Véanse [desktop](captures/desktop.png),
[móvil](captures/mobile.png) y las [mediciones](captures/results.json).
