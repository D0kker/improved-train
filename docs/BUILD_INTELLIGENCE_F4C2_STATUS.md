# F4C — Estado de cierre operativo

Fecha: 2026-12-09. La implementación y validación local de F4C está terminada. El PO aplazó las acciones IAM Roles Anywhere y PKI a #155 como deuda técnica. No se modificó AWS ni se generó CA definitiva. La siguiente prioridad es F5A: conexión temporal del backend mediante SSO DataTester.

## Hecho y validado

- IAM v5 completo generado desde el baseline de Identity Center entregado por el PO. Conserva ocho statements Provisioner, DataTester, asignaciones, parámetros, outputs y logical IDs. El diff deja visibles solo el delta IAM y el nuevo rol de ejecución.
- `aws cloudformation validate-template` aceptó v5 y reportó `CAPABILITY_NAMED_IAM`; `cfn-lint 1.62.0` aprobó v5 y el template runtime. Cuotas IAM evaluadas.
- Docker PKI construido como `improved-train-pki:1.0.0`; `docker compose config`, modo no root, red `none`, rootfs read-only y ciclo efímero completo de CA/CSR/firma/verificación/CRL/revocación/backup/restore aprobados.
- Sin Change Sets, aprovisionamiento de Roles Anywhere, cambios DynamoDB ni material criptográfico real. Sesión de 900 segundos y feature flags apagados. #114 mantiene bloqueados los datos Riot reales.

## Secuencia aplazada a #155

No ejecutar ahora estas operaciones. Cuando el PO retome #155, la secuencia será:

1. Administrador revisa y despliega [`improved-train-permission-sets-v5.yaml`](../improved-train-permission-sets-v5.yaml), limitando el Change Set a Modify Provisioner y Add del rol CFN dedicado.
2. Tras la intervención administrativa, el propietario crea `/data/pki` con permisos 0700, ejecuta `scripts/pki.sh init` y `scripts/pki.sh init-ca` en TTY, completa el respaldo cifrado fuera del servidor y firma CSR con `scripts/pki.sh sign ID`.
3. Codex verifica permisos, prepara y presenta el Change Set runtime inicial apagado, importa CRL, configura el runtime y ejecuta pruebas AWS autorizadas con [`test-build-intel-runtime-aws.sh`](../scripts/test-build-intel-runtime-aws.sh). Se limpia solo el manifiesto sintético con DataTester.
4. Ejecutar negativas autorizadas, renovación de credenciales, confirmar DynamoDB intacto y deshabilitar Trust Anchor/Profile mediante Change Set. Luego cerrar F4C y avanzar a F5A.

La secuencia completa, comandos exactos, riesgos IAM residuales y acciones del PO están en [`BUILD_INTELLIGENCE_F4C2_HANDOFF.md`](BUILD_INTELLIGENCE_F4C2_HANDOFF.md). No repetir las pruebas F4B.4.
