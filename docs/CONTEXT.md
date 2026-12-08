# Contexto compacto

Actualizado: 2026-11-30. El código y el estado real prevalecen sobre documentación histórica.

- Producto: PROJECT ECHO analiza partidas terminadas y encuentros históricos; las inferencias no verifican grupos ni identidades ocultas.
- Identidad interna: PUUID; Riot ID es mutable. La clave Riot solo existe como secreto de runtime en API/worker, nunca en navegador o Git.
- Arquitectura vigente: D-042, API stateless por solicitud, sin PostgreSQL, Redis ni jobs en el runtime actual; caché acotada es optimización, no fuente funcional. D-043 limita admisión y cuota por proceso. D-044 añade clasificación independiente con caché temporal.
- Frontend Next.js 16/React 19; API ASP.NET Core .NET 10. Pruebas ordinarias usan Riot simulado. Compatibilidad arm64 y amd64.
- Checkout observado: `main` en `6b452208`; UX-MATCH-01 y UX-PLAYER-01 están sin commit. Evidencia y límites: [checkpoint](SESSION_CHECKPOINT.md) y [contexto vivo](PROJECT_CONTEXT.md).
- Integración: #106 y #107 se incluyen en #108; los tres siguen abiertos como Draft. Véase [auditoría](audits/INTEGRATION_AUDIT.md). Los cambios UX locales solapan con #108.
- Pendientes: revisión visual de UX local, build frontend final, alerta de seguridad Next 16.4.2 y reconciliación del runbook histórico. La versión desplegada no se verificó en esta auditoría.
- Fuentes: [decisiones](DECISIONS.md), [tareas](TODO.md), [plan RELEASE-06](releases/ECHO_RELEASE_06_PLAN.md). Los documentos de release conservan evidencia histórica; no autorizan despliegues.
