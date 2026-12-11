# ECHO-CHAMPION-ITEMS-02 — diseño previo a consultas

Base verificada: #160 abierto, HEAD 086d2e3, apilado sobre Tier List. Rama aislada
feature/echo-champion-items-02. Sin despliegue compartido ni cambios de esquema.

## Evidencia del modelo

matches distingue detail_complete/timeline_complete. participants.inventory guarda
los siete slots finales (cero/null vacíos), no la secuencia ni cantidades compradas.
performance conserva roleBoundItemId separado. timeline_events almacena tipo,
timestamp_ms, event_id estable y before/after IDs; details incluye isPartial y
revertedBySourceOrder. Las 248.579 compras observadas al inspeccionar tenían la
anotación de deshacer. participant_frames permite verificar inicio t=0 y alcance
de ventana, pero no contiene inventario completo. v_champion_build_order expone
el ledger; sus filtros no reemplazan el contexto compartido de Insights.

item_catalog de PostgreSQL tiene 863 objetos por parche 16.23/16.24 y versión
exacta, nombres, componentes, mejoras y item_kind. No guarda tags Boots de Data
Dragon: Boots 1001 es component_or_upgradeable, como algunas botas mejoradas.
Trinkets son item_kind=trinket. terminal_recipe_item identifica objetos con receta
sin mejora posterior; standalone mezcla objetos de inicio y otras identidades,
por tanto no basta para declarar un objeto completo. El catálogo web aporta
nombres localizados, sprites y tag Boots, pero la clasificación estadística no
puede depender del navegador ni de una nueva consulta externa.

## Reconstrucción inicial

Se reutiliza TimelinePurchaseProcessor.Reconstruct por participante. Estado efectivo
al final de 0–120s (configuración ChampionInsights:StartingWindowSeconds), **no una
medición exacta del instante de salir de la fuente**. Orden timestamp/event_id.
Compras agregan una unidad; ventas/destrucciones la retiran; UNDO retira beforeId
y restaura afterId; transformaciones reemplazan la identidad anterior. Cantidades
se conservan. No usar la marca global de compra revertida para borrar compras
cuyo undo ocurre fuera de la ventana: se reconstruye cronológicamente.

Se exige timeline completo, frames t=0 y un frame >= fin de ventana. Eventos
parciales, transiciones sin origen comprobable, IDs sin catálogo o reconstrucción
inconsistente dejan la observación sin cobertura. Se excluyen eventos/trazas de
trinkets de la clave; una transición ambigua entre categorías también se excluye.
Solo combinaciones no vacías verificadas. La clave canónica ordena ID:cantidad.
No se infieren objetos otorgados automáticamente que no tengan evidencia suficiente.

## Clasificación y fuentes

- Botas: grafo de recetas por parche a partir de Boots ID1001 **existente en el
  catálogo validado**, siguiendo component_ids. Se excluye el componente básico;
  descendientes directos son botas estándar, niveles posteriores son mejoras.
  No se adivinan botas por nombre. Validación adicional contra el catálogo
  visual 16.24.1: raíz1001 y 18 descendientes tienen tag Boots; ID3172 no lo
  tiene, pero es una mejora terminal explícita de 3006 en la receta del parche,
  por lo que se identifica como upgrade, nunca como bota estándar. Si falta el catálogo raíz, sin cobertura.
  Fuente: compras efectivas anotadas no revertidas en timeline completo, una
  observación por tipo/participante. Cambiar botas permite varios tipos; los
  porcentajes no deben sumar 100. No inferir compra de botas otorgadas por misión.
- Trinkets: IDs3340/3363/3364 únicamente si el catálogo del parche confirma su
  clase trinket. Unión de equipamiento final válido y eventos verificables de
  uso/adquisición; nunca llamar compra al equipamiento gratuito. Una observación
  por tipo/participante. Mostrar los tres, incluso con cero observaciones; tasa
  sin muestra se presenta como no disponible. Es cobertura de uso observado,
  no prueba de haber capturado todos los cambios gratuitos posibles.
- Finales: inventario final de siete slots válido, IDs conocidos y deduplicados;
  solo terminal_recipe_item, excluyendo grafo de botas/trinkets. Consumibles,
  componentes, standalone ambiguos y vacíos quedan fuera. Esta decisión
  conservadora puede omitir objetos completos sin receta; se documenta en UI.

Denominadores: inicio reconstruible; botas con historial de compras verificable;
trinkets con timeline de uso verificable o inventario final válido; finales con
inventario final válido. Ausencia verificable de un tipo cuenta en el denominador,
no como victoria/derrota de ese objeto. Inventarios sin catálogo no son evidencia
de clasificación. Las cifras antiguas de resumen/runas/matchups no cambian.
Frecuencia descendente, luego Wilson inferior, WR y clave/ID estable. Límites
2/2/3/8. Wilson compartido; sin mínimo de muestra.

## Arquitectura

Un único SQL parametrizado comparte ChampionObservationSql, selecciona contexto,
recupera catálogo del parche y proyecta por observación solo inventario, eventos
iniciales y conjuntos deduplicados de IDs adquiridos/observados; sin PUUID ni JSONB
de eventos completos en la respuesta. Agregación/reconstrucción reutilizable en
Application. Pool, async, cancelación, timeout y caché existentes. DTOs nuevos
aditivos; Items antiguo se conserva por compatibilidad, pero sale de la UI.
Assets web consultan la versión del catálogo efectivo, con fallback ID y sin
ocultar estadísticas cuando falle el recurso visual. Sin dependencias nuevas.
