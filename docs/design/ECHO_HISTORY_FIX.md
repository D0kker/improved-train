# ECHO-HISTORY-FIX

Base: main 3267ba54b83be617be2e60b35dd41b6cb3b1da84.

El slot role-bound se representa primero, seguido por los seis slots originales
y el trinket. Con catálogo disponible se reserva la posición vacía dedicada;
sin catálogo ni roleBoundItemId se conserva el respaldo de siete slots. No se
infiere el ID por rol y no se extraen botas de los seis slots normales.

Los tooltips cierran por mouse/pointerleave, blur, Escape y scroll (incluido
scroll de contenedores). Los listeners globales se limpian al cerrar/desmontar;
el tooltip usa pointer-events:none y aria-describedby enlaza su ID.

## Causa del aparente bloqueo de pruebas

Ambos await user.tab() resolvían y cleanup terminaba. El segundo Tab cerraba
el tooltip anterior y abría el del siguiente objeto. Una expectativa incorrecta
comparaba ese nodo React con null: Node intentaba inspeccionar su árbol para
imprimir el diff y el proceso terminaba con fallo de archivo sin aserción útil.
La instrumentación writeSync mostró tab1 end, tab2 end y cleanup end; una
aserción booleana con HTML acotado reveló el tooltip nuevo _r_1_ con texto
«Espacio de objeto vacío». No se demostró un fallo de findByRole ni del runner;
las atribuciones anteriores a waitFor eran incorrectas.

La prueba mínima con setup DOM precargado pasó. La corrección verifica cierre
por ID anterior, ausencia de aria-describedby en el botón previo y un solo
tooltip asociado al nuevo foco. Scroll nativo se envuelve en act para completar
su actualización React antes de consultar. Consultas getByRole se usan tras
interacciones user-event ya completadas.

## Evidencia

Cinco casos ejecutados en procesos independientes: Tab, Shift+Tab, Escape,
scroll y transición entre objetos: todos pasan. Archivo de inventario: 10/10.
Suite frontend: 115/115. Lint, type-check, build y diff-check forman la puerta
de publicación. No se agregan dependencias ni se cambia backend.

Capturas en navegador pendientes: no hay navegador instalado. La evidencia
DOM es JSDOM; no equivale a una revisión visual en navegador real.
