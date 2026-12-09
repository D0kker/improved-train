# Checklist visual Echo UI v1

Aplicar a cada pantalla nueva o rediseñada antes de pedir revisión del PO.

- [ ] Usa tokens `--echo-*`; no añade colores o spacing mágicos repetidos.
- [ ] Mantiene jerarquía de headings, foco visible y navegación completa por teclado.
- [ ] Todos los controles tienen objetivo táctil mínimo de 44 px.
- [ ] Loading, vacío, error, parcial y éxito tienen texto y no dependen solo del color.
- [ ] ES/EN/PT-BR soportan textos largos sin overflow horizontal a 390 px.
- [ ] Se revisaron 390×844, 768×1024, 1280×800 y 1440×900.
- [ ] Se comprobó contraste focalizado de texto, estados, controles e indicadores; no se afirma WCAG integral sin evaluación completa.
- [ ] La pantalla no llama Riot desde el navegador ni expone secretos o PUUID innecesarios.
- [ ] Las reservas `AdSlot` están desactivadas por defecto, no muestran placeholders en producción y no bloquean el contenido.
- [ ] Se ejecutaron pruebas focalizadas, lint, type-check, build, `docker compose config` y `git diff --check` según el alcance.
