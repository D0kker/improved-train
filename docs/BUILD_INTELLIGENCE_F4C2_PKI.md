# F4C — Revisión de runtime y runbook PKI

El PO aplazó IAM Roles Anywhere y PKI como deuda técnica a #155; no ejecutar los pasos de aprovisionamiento de este documento hasta retomar esa historia. La siguiente prioridad es F5A con SSO DataTester. El workflow PKI operativo está implementado con [`docker-compose.pki.yml`](../docker-compose.pki.yml) y [`scripts/pki.sh`](../scripts/pki.sh). La configuración/valores que siguen en la parte histórica de este documento quedan supersedidos donde difieran: CA cifrada 1825 días, certificados cliente 90 días, renovación recomendada T−30 y custodia aprobada por el propietario en `/data/pki/improved-train-dev/`. Ver el [handoff ejecutable](BUILD_INTELLIGENCE_F4C2_HANDOFF.md) para comandos de CA, CSR, firma, renovación, revocación, CRL, respaldo/restore y la secuencia de cierre. No se generó CA real ni se desplegó AWS.

**Estado al 2026-12-09.** Arquitectura y custodia de CA aprobadas; IAM v5 y PKI Docker implementados y validados localmente. Pendientes la actualización administrativa de Identity Center, la inicialización interactiva de CA y las pruebas AWS runtime. Alcance: worker-1 en Development, cuenta 549509005555, región us-east-1. Mantener BuildIntelligence__Api__Enabled y BuildIntelligence__DynamoDb__Enabled en false durante toda la validación. #114 mantiene bloqueadas la ingesta real, el backfill y la API pública.

## Contrato del template runtime

| Recurso | Semántica esperada |
| --- | --- |
| RuntimeTrustAnchor | CERTIFICATE_BUNDLE con un solo PEM público de CA de hasta 4096 bytes. Enabled depende de EnableRuntimeIdentity, cuyo valor predeterminado es la cadena false. |
| RuntimeRole | improved-train-builds-runtime-dev confía en rolesanywhere.amazonaws.com con sts:AssumeRole, sts:SetSourceIdentity y sts:TagSession. Exige en conjunto el ARN canónico del anchor, cuenta 549509005555, CN improved-train-builds-runtime-dev y URI spiffe://improved-train/dev/worker-1/build-runtime. |
| RuntimeProfile | Solo el rol dedicado. Mapea x509Subject/CN y x509SAN/URI, fija sesiones de 900 s, rechaza nombres de sesión personalizados y comparte la condición Enabled del anchor. |
| Política administrada | improved-train-builds-runtime-dev concede DescribeTable y PutItem sobre improved-train-builds-dev, y Query sobre la tabla y el índice by-build-dimension. La versión efectiva de la política puede cambiar independientemente del stack de identidad. |

AWS deriva SourceArn y SourceAccount del anchor y mapea el primer SAN URI. El perfil de emisión y el preparador exigen un solo SAN URI. El trust del rol vincula el anchor. El propietario AWS debe verificar que solo el perfil F4C incluya el rol y restringir quién puede asociarlo a otros perfiles para sostener el límite de 900 s. [Plantilla de identidad](../infrastructure/aws/build-intelligence-roles-anywhere.yaml), [plantilla de datos](../infrastructure/aws/build-intelligence.yaml), [confianza](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/trust-model.html), [mapeo](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/attribute-mapping-and-trust-policy.html) y [duración efectiva](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/authentication-create-session.html).

### Nombres y rol de ejecución

La propuesta IAM condiciona CreateChangeSet al nombre exacto y al RoleArn de la petición. Tanto CREATE como UPDATE deben pasar explícitamente --role-arn arn:aws:iam::549509005555:role/improved-train-runtime-identity-dev-cfn-execution. Verificar que el nombre anterior ya no esté pendiente antes de reutilizarlo. Para `continue-update-rollback`, la política exige el RoleArn explícito; `cancel-update-stack` queda separado porque no recibe RoleArn. La comprobación del rol provisionado y sus permisos efectivos sigue pendiente. [Propuesta IAM F4C.2](../infrastructure/aws/build-intelligence-f4c2-permission-set.candidate.json).

| Operación | Tipo | Nombre exacto | EnableRuntimeIdentity |
| --- | --- | --- | --- |
| Alta deshabilitada | CREATE | f4c-runtime-identity-dev-initial | false |
| Habilitar | UPDATE | f4c-runtime-identity-dev-enable | true |
| Deshabilitar | UPDATE | f4c-runtime-identity-dev-disable | false |
| Revertir una activación | UPDATE | f4c-runtime-identity-dev-rollback | false |

### Comparación semántica para el Change Set

1. Registrar hash del template y huella SHA-256 sobre el DER del PEM público. En CREATE, usar como base el contrato anterior. En UPDATE, tomar como base el template y parámetros vigentes, los ARN efectivos, la política de confianza efectiva y el documento de la versión predeterminada de la política administrada.
2. Comparar estructuras CloudFormation, normalizar intrínsecos cortos y largos, y resolver las referencias con parámetros, cuenta, región y ARN efectivos. Ignorar formato y orden de claves. Comparar como conjuntos las acciones IAM, los recursos IAM, los tags por clave y los roles del perfil. Comparar el PEM por huella DER y el trust por principal, acciones, operadores y valores exactos. Verificar los tres outputs ARN, la cuenta, región, tabla, el rol de ejecución de CloudFormation y toda política adicional en el rol runtime.
3. Revisar describe-change-set con --include-property-values y todas sus páginas. El CREATE inicial añade los tres recursos con perfil y anchor apagados. Un UPDATE de activación o apagado modifica exclusivamente Enabled del perfil y del anchor, con Replacement=False. Resolver cualquier detalle dinámico contra los valores efectivos. Detener ante cambios sin explicación, sustituciones, borrados o entradas del stack de datos.
4. Tras ejecutar, comparar contra las lecturas efectivas del anchor, perfil y rol. Confirmar estado de ambos flags, huella, mapeos, duración, ARN y política efectiva. Registrar ID, estado y hora UTC. Una discrepancia impide dar el cambio por validado. [Change Sets](https://docs.aws.amazon.com/AWSCloudFormation/latest/UserGuide/using-cfn-updating-stacks-changesets.html), [anchor](https://docs.aws.amazon.com/AWSCloudFormation/latest/TemplateReference/aws-resource-rolesanywhere-trustanchor.html) y [perfil](https://docs.aws.amazon.com/AWSCloudFormation/latest/TemplateReference/aws-resource-rolesanywhere-profile.html).

## Ceremonia, emisión y aprovisionamiento

La implementación ejecutable y los comandos definitivos están en el [handoff F4C](BUILD_INTELLIGENCE_F4C2_HANDOFF.md). La decisión de arquitectura y custodia ya está aprobada: CA Development RSA-4096 cifrada a 1825 días, certificados cliente RSA-3072 a 90 días, renovación T−30, SAN URI único, sesiones AWS de 900 segundos y custodia local en `/data/pki/improved-train-dev/`. El contenedor PKI no tiene red ni privilegios, usa rootfs de solo lectura y expone solo los directorios PKI. Esto no constituye una frontera frente a root/administradores Docker.

La sesión Provisioner no puede crear el stack administrativo Identity Center. El administrador debe desplegar primero la plantilla v5, con cambios revisados y aprobados. Luego el propietario ejecuta `scripts/pki.sh init-ca` personalmente desde TTY; no se solicita ni se almacena el passphrase. Codex prepara el CSR, el Change Set runtime y la secuencia de CRL/pruebas después de esas intervenciones. No se ejecutan despliegues sin autorización de cada cambio.

## Aprovisionamiento y pruebas autorizadas

Usar la secuencia ejecutable única del [handoff F4C](BUILD_INTELLIGENCE_F4C2_HANDOFF.md), que crea/revisa sin ejecutar el Change Set inicial, importa y actualiza CRL, verifica el trust, ejecuta el harness runtime renovable, limpia mediante DataTester, cubre negativas y deja Trust Anchor/Profile apagados. El harness AWS existente es [`scripts/test-build-intel-runtime-aws.sh`](../scripts/test-build-intel-runtime-aws.sh); se requiere `--authorized-f4c2` más permisos y autorización de ventana. No repetir F4B.4.

Mantener ambos flags de Build Intelligence en `false`, tabla y límites sin cambios, y #114 como bloqueo de datos reales.

## Deshabilitar por IaC y rollback

Ejemplo futuro para Bash con AWS CLI y jq, tras verificar cuenta, stack estable y rol de servicio de CloudFormation vinculado. Usar el nombre reservado para la operación. El siguiente bloque prepara y muestra el apagado para revisión.

~~~bash
set -euo pipefail
umask 077
stack=improved-train-runtime-identity-dev
change=f4c-runtime-identity-dev-disable
role_arn=arn:aws:iam::549509005555:role/improved-train-runtime-identity-dev-cfn-execution
cfn=(aws --profile improved-train-personal --region us-east-1 cloudformation)
update_params=$(mktemp)
trap 'rm -f -- "$update_params"' EXIT

jq -n --arg enabled false '
  (["CaCertificatePem", "RuntimeCertificateCommonName", "RuntimeCertificateSanUri"]
    | map({ParameterKey: ., UsePreviousValue: true}))
  + [{ParameterKey: "EnableRuntimeIdentity", ParameterValue: $enabled}]
' > "$update_params"

change_id=$("${cfn[@]}" create-change-set --stack-name "$stack" \
  --change-set-name "$change" --change-set-type UPDATE --use-previous-template \
  --capabilities CAPABILITY_NAMED_IAM --role-arn "$role_arn" --parameters "file://$update_params" \
  --resource-types AWS::IAM::Role AWS::RolesAnywhere::TrustAnchor AWS::RolesAnywhere::Profile \
  --query Id --output text)
"${cfn[@]}" wait change-set-create-complete --stack-name "$stack" --change-set-name "$change_id"
"${cfn[@]}" describe-change-set --stack-name "$stack" --change-set-name "$change_id" \
  --include-property-values
~~~

Si AWS informa que el Change Set está vacío, comprobar ambos flags efectivos y el rechazo desde un proceso nuevo. Investigar cualquier diferencia entre el stack y los recursos efectivos antes de certificar el apagado. Tras aprobar los dos cambios esperados, ejecutar en la misma sesión.

~~~bash
"${cfn[@]}" execute-change-set --stack-name "$stack" --change-set-name "$change_id"
"${cfn[@]}" wait stack-update-complete --stack-name "$stack"
~~~

- **Apagado confirmado.** Verificar Enabled=false en anchor y perfil. Probar una instancia nueva con la pareja válida y retirar el contenedor candidato al terminar. El apagado corta la emisión nueva. Para un apagado planificado esperar al menos 900 s desde la última emisión posible y verificar el cese de acceso.
- **Contención inmediata.** Si hay compromiso o IaC se retrasa, el propietario AWS puede detener el candidato y deshabilitar directamente perfil y anchor bajo el procedimiento de incidentes. Registrar el drift y reconciliar el stack a false. Revocar las sesiones activas del rol con una hora de corte posterior a la última emisión posible. Si se dispone de una sesión de control previa en memoria, comprobar que DescribeTable queda denegado. GetCallerIdentity puede seguir respondiendo pese a una denegación IAM. Revisar la política temporal de revocación antes de retirarla. [Revocar sesiones IAM](https://docs.aws.amazon.com/IAM/latest/UserGuide/id_roles_use_revoke-sessions.html) y [GetCallerIdentity](https://docs.aws.amazon.com/STS/latest/APIReference/API_GetCallerIdentity.html).
- **Revocación del cliente.** El custodio ejecuta «openssl ca -config ca.cnf -revoke certificado-afectado.crt -crl_reason keyCompromise», regenera la CRL y comprueba su firma. El propietario AWS publica y verifica el rechazo. Si se compromete la CA, mantener el apagado y revocar las sesiones del rol. El material afectado queda excluido del rollback.
- **Fallo de actualización.** Revisar eventos y flags efectivos. Un rollback automático puede restaurar true tras un apagado fallido. Aplicar contención si hace falta y reconciliar nuevamente a false con el stack estable. En UPDATE_ROLLBACK_FAILED, el propietario AWS diagnostica la causa, la corrige y usa continue-update-rollback con --role-arn "$role_arn". Comprobar los recursos efectivos antes de reintentar. Para revertir una activación, preparar el UPDATE con false y el nombre f4c-runtime-identity-dev-rollback. [Recuperación de rollback](https://docs.aws.amazon.com/AWSCloudFormation/latest/UserGuide/using-cfn-updating-stacks-continueupdaterollback.html).

## Evidencia local

- cfn-lint 1.62.0 pasó con las dos plantillas en us-east-1. Una comparación local de las estructuras confirmó que el cambio false ↔ true se limita a Enabled en el anchor y el perfil, y que el trust y la política de datos tienen el alcance descrito.
- Con material efímero se comprobó emisión desde el perfil OpenSSL documentado, aceptación del certificado por el preparador, firma de la CRL, rechazo tras revocar y rechazo por expiración.
- El [test existente](../scripts/test-build-intel-runtime-pki.sh) pasó con una CA efímera de un día, ARN ficticios y Compose en linux/amd64. Verificó los rechazos de SAN y clave incongruentes, usuario sin root, tres mounts de solo lectura, firma con el helper 1.8.6 y HTTP 200 con la sonda AWS desactivada, sin red ni puertos publicados en el contenedor.
- En este cierre no se desplegaron cambios AWS ni se generó la CA definitiva. Quedan las acciones humanas consolidadas en el [handoff F4C](BUILD_INTELLIGENCE_F4C2_HANDOFF.md): plantilla administrativa v5, inicialización interactiva de CA y autorización de Change Set/pruebas runtime. La arquitectura y custodia local están aprobadas; #114 sigue bloqueando ingesta real.
