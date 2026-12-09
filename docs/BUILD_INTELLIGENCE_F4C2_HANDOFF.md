# F4C — entrega operativa IAM v5 y PKI Docker

Fecha: 2026-12-09. Cuenta `549509005555`, región `us-east-1`, servidor `worker-1`.
El PO aplazó IAM Roles Anywhere y PKI a #155 como deuda técnica. No ejecutar este handoff hasta retomar #155. No se actualizó CloudFormation, no se aprovisionó IAM Roles Anywhere y no se creó la CA definitiva.

## Artefactos administrativos listos

- [`improved-train-permission-sets-v5.yaml`](../improved-train-permission-sets-v5.yaml): plantilla completa derivada del baseline entregado por el PO.
- [`improved-train-permission-sets-v4-v5.diff`](../improved-train-permission-sets-v4-v5.diff): diff semántico legible del baseline a v5.
- [`scripts/prepare-f4c2-identity-template.py`](../scripts/prepare-f4c2-identity-template.py): generador reproducible con aserciones de preservación.
- [`infrastructure/aws/build-intelligence-f4c2-permission-set.candidate.json`](../infrastructure/aws/build-intelligence-f4c2-permission-set.candidate.json): paquete IAM base utilizado por el generador.

La plantilla conserva los ocho statements originales de Provisioner, los recursos lógicos, parámetros, outputs, DataTester Permission Set y ambas asignaciones. El delta esperado es `Modify ProvisionerPermissionSet` y `Add F4CRuntimeIdentityExecutionRole`. No contiene permisos de administración de Identity Center ni `AdministratorAccess`. La sesión activa puede validar plantillas, pero no desplegar esta actualización administrativa.

Validaciones: generador y comparaciones semánticas pasaron; `aws cloudformation validate-template` aceptó la plantilla y reportó `CAPABILITY_NAMED_IAM`. `cfn-lint 1.62.0` terminó con exit 0 en contenedor Python fijado. Access Analyzer `ValidatePolicy` y simulación contra AWS fueron denegados/no disponibles en el permiso actual; v5 incorpora validación Access Analyzer y simulación de políticas candidatas para después del cambio. No se creó Change Set administrativo.

### Revisión IAM que debe acompañar al Change Set administrativo

El rol de ejecución queda limitado al stack runtime, al rol `improved-train-builds-runtime-dev`, a la política administrada `improved-train-builds-runtime-dev`, al anchor/profile etiquetados y a los tipos de recurso permitidos. `iam:PassRole` apunta a ese rol de runtime y exige `rolesanywhere.amazonaws.com`; el Provisioner solo puede pasar el rol CloudFormation dedicado al servicio CloudFormation. No se permite `iam:UpdateAssumeRolePolicy` ni modificar documentos de políticas.

Hay dos límites que el administrador debe revisar explícitamente:

1. IAM no ofrece una condición para inspeccionar el contenido `AssumeRolePolicyDocument` dentro de `iam:CreateRole`. El permiso se limita al nombre/ARN y tags del rol, los tipos de recurso del Change Set están restringidos y no se concede actualización posterior del trust. Antes de ejecutar cada Change Set runtime, revisar sus propiedades completas y confirmar el trust previsto del anchor/cuenta/CN/SAN.
2. `rolesanywhere:ImportCrl` no admite ARN de recurso ni condición sobre Trust Anchor. Se limita a `us-east-1` y requiere tags exactos del proyecto en la misma llamada; no concede etiquetado separado de CRL. La API no permite que IAM ate la importación a un anchor concreto. No etiquetar otros CRL con esos tags.

La plantilla tiene 27 statements Provisioner: 8 conservados y 19 nuevos. InlinePolicy Provisioner: 9,414 bytes sin espacios de 10,240 permitidos y 9,414 bytes totales de 32,768. Política inline del rol CFN: 5,510 bytes sin espacios de 10,240. AWS requiere `CAPABILITY_NAMED_IAM` por el rol nuevo. La documentación AWS describe `ImportCrl` sin recurso IAM y permite simular políticas candidatas con `iam:SimulateCustomPolicy` ([Roles Anywhere](https://docs.aws.amazon.com/service-authorization/latest/reference/list_rolesanywhere.html), [IAM Simulator](https://docs.aws.amazon.com/IAM/latest/UserGuide/permissions-required_policy-simulator.html), [CloudFormation](https://docs.aws.amazon.com/service-authorization/latest/reference/list_cloudformation.html)).

## Acciones administrativas imprescindibles

Un administrador con permisos existentes de actualización de Identity Center debe revisar y desplegar el archivo v5 desde consola. No necesita entregar credenciales al Provisioner. En CloudFormation, crear Change Set `f4c-identity-center-rolesanywhere-v5` tipo UPDATE, `CAPABILITY_NAMED_IAM`, y parámetros/valores actuales del stack; inspeccionar valores y exigir únicamente modificación de Provisioner Permission Set y adición del rol de ejecución. No ejecutar hasta aprobar el diff. Tras la ejecución, renovar SSO y verificar política/rol con `get-role`, `list-role-policies` e IAM Policy Simulator. No cambiar asignaciones.

Después de los cambios administrativos y de la emisión de CA, Codex prepara el Change Set runtime con este bloque desde la raíz del checkout. El certificado de CA es público; el archivo de parámetros temporal se elimina al terminar. El comando crea/revisa el Change Set, pero no lo ejecuta:

```bash
set -euo pipefail
umask 077
stack=improved-train-runtime-identity-dev
change=f4c-runtime-identity-dev-initial
role_arn=arn:aws:iam::549509005555:role/improved-train-runtime-identity-dev-cfn-execution
ca_pem=$(cat /data/pki/improved-train-dev/ca/ca.crt)
params=$(mktemp)
trap 'rm -f -- "$params"' EXIT
jq -n --arg ca "$ca_pem" '[
  {ParameterKey:"EnableRuntimeIdentity",ParameterValue:"false"},
  {ParameterKey:"CaCertificatePem",ParameterValue:$ca},
  {ParameterKey:"RuntimeCertificateCommonName",ParameterValue:"improved-train-builds-runtime-dev"},
  {ParameterKey:"RuntimeCertificateSanUri",ParameterValue:"spiffe://improved-train/dev/worker-1/build-runtime"}
]' > "$params"
aws --profile improved-train-personal --region us-east-1 cloudformation create-change-set \
  --stack-name "$stack" --change-set-name "$change" --change-set-type CREATE \
  --template-body file://infrastructure/aws/build-intelligence-roles-anywhere.yaml \
  --parameters "file://$params" --capabilities CAPABILITY_NAMED_IAM --role-arn "$role_arn" \
  --resource-types AWS::IAM::Role AWS::RolesAnywhere::TrustAnchor AWS::RolesAnywhere::Profile
aws --profile improved-train-personal --region us-east-1 cloudformation wait change-set-create-complete \
  --stack-name "$stack" --change-set-name "$change"
aws --profile improved-train-personal --region us-east-1 cloudformation describe-change-set \
  --stack-name "$stack" --change-set-name "$change" --include-property-values
```

Revisar TrustAnchor, rol, Profile, todas las propiedades, tags, policy ARN, CN/SAN, duración 900 s y `Enabled=false` antes de solicitar aprobación. Solo después de aprobación explícita se puede ejecutar `aws --profile improved-train-personal --region us-east-1 cloudformation execute-change-set --stack-name improved-train-runtime-identity-dev --change-set-name f4c-runtime-identity-dev-initial`. La CRL se importa luego, aún con anchor/profile apagados:

```bash
anchor_arn=arn:aws:rolesanywhere:us-east-1:549509005555:trust-anchor/ID_DEVUELTO_POR_CFN
crl_id=$(aws --profile improved-train-personal --region us-east-1 rolesanywhere import-crl \
  --name improved-train-build-intel-dev-crl \
  --crl-data fileb:///data/pki/improved-train-dev/crl/ca.crl \
  --trust-anchor-arn "$anchor_arn" \
  --tags '[{"key":"Project","value":"improved-train"},{"key":"Environment","value":"dev"},{"key":"Workload","value":"build-intelligence"},{"key":"Name","value":"improved-train-build-intel-dev-crl"}]' \
  --query 'crl.crlId' --output text)
aws --profile improved-train-personal --region us-east-1 rolesanywhere get-crl \
  --crl-id "$crl_id" --query 'crl.[crlArn,trustAnchorArn,enabled,name]' --output table
```

Después de cada `scripts/pki.sh revoke ...` y generación de CRL, subir el contenido al CRL existente usando `rolesanywhere update-crl --crl-id "$crl_id" --crl-data fileb:///data/pki/improved-train-dev/crl/ca.crl`; volver a consultar `get-crl`. Los tags de importación se condicionan en IAM; IAM no comprueba que el ARN Trust Anchor de la petición sea el del proyecto. Nunca sustituir el marcador de ARN por otro anchor. No ejecutar estas órdenes en esta fase.

## PKI: Docker aislado y archivos locales

- Compose independiente: [`docker-compose.pki.yml`](../docker-compose.pki.yml); imagen `improved-train-pki:1.0.0` basada en Alpine `3.25.0` por digest, OpenSSL `3.5.10-r0`.
- Wrapper: [`scripts/pki.sh`](../scripts/pki.sh). Scripts: [`infrastructure/pki/pki-container.sh`](../infrastructure/pki/pki-container.sh), configuración [`ca.cnf`](../infrastructure/pki/ca.cnf).
- Ubicación de custodia elegida: `/data/pki/improved-train-dev/`. Árbol separado `ca/`, `issued/`, `csr/`, `crl/`, `db/`, `client-private/`, `backups/`, `config/`.
- El contenedor no tiene red, puertos, socket Docker ni privilegios; FS raíz read-only y solo los mounts PKI habilitados son escribibles. Opera como el UID/GID del propietario sin root. Esto no aísla frente a root/administradores de Docker.
- CA Development RSA-4096 cifrada, vigencia 1825 días; cliente RSA-3072, 90 días; URI SAN exacto `spiffe://improved-train/dev/worker-1/build-runtime`; sesión Roles Anywhere 900 s. Renovar certificado de cliente a más tardar T−30. La contraseña se introduce en TTY de OpenSSL: no ponerla en argumentos, variables, archivos ni prompts.

Como `/data` pertenece a root y `/data/pki` todavía no existe, el propietario debe crear una sola vez el directorio padre con su cuenta. En `worker-1`:

```bash
sudo install -d -o dokker -g dokker -m 0700 /data/pki
cd /tmp/improved-train-build-intel
scripts/pki.sh init
```

`init` crea el árbol vacío con modo 0700 y copia la configuración aprobada; no genera CA ni claves. La cuenta propietaria debe ser la que ejecutará los comandos Docker.

El propietario inicializa la CA, personalmente y en terminal interactiva:

```bash
cd /tmp/improved-train-build-intel
scripts/pki.sh init-ca
```

OpenSSL solicita y confirma el passphrase de CA en TTY. La llave cifrada queda en `/data/pki/improved-train-dev/ca/private/ca.key`. El certificado público es `ca/ca.crt`; no compartir la clave privada.

### Clave, CSR, firma y entrega

El propietario/operador autorizado crea clave de cliente y CSR en `worker-1`:

```bash
scripts/pki.sh client-key-csr worker-1-runtime-v1
scripts/pki.sh verify worker-1-runtime-v1
```

La clave queda en `client-private/worker-1-runtime-v1.key`; el CSR público en `csr/worker-1-runtime-v1.csr`. Revisar el CN y SAN fijados por el perfil. El CSR no contiene la clave privada. Para firmar personalmente como custodio:

```bash
scripts/pki.sh sign worker-1-runtime-v1
scripts/pki.sh verify worker-1-runtime-v1
scripts/pki.sh gen-crl
scripts/pki.sh expiry
```

La operación `sign` solicita el passphrase CA por TTY. Certificado emitido: `issued/worker-1-runtime-v1.crt`. Copiar al runtime solo el certificado, la clave de cliente y el certificado público de CA mediante el preparador/harness existente; no montar `ca/private` en backend.

### Renovación, revocación y respaldo

```bash
scripts/pki.sh renew worker-1-runtime-v1
scripts/pki.sh revoke worker-1-runtime-v1 keyCompromise
scripts/pki.sh gen-crl
scripts/pki.sh backup
```

`renew` crea una clave/certificado nuevo sin destruir el anterior. Cambiar runtime y comprobar STS antes de revocar la serie anterior. `revoke` actualiza la base OpenSSL y CRL local; importar la CRL nueva a Roles Anywhere y verificar rechazo antes de retirar la clave.

`backup` pide el passphrase de cifrado del archivo dos veces y después el passphrase de la CA para firmar. Produce archivo cifrado, firma y certificado público bajo `backups/`; mover los tres a almacenamiento separado bajo custodia del propietario. Para recuperación, preparar un árbol vacío con `scripts/pki.sh init`, copiar los tres artefactos a `backups/` e indicar solo el identificador (nombre base sin sufijo):

```bash
scripts/pki.sh restore improved-train-dev-AAAAmmddTHHMMSSZ
scripts/pki.sh expiry
```

El restore comprueba firma, passphrase, rutas del archivo y estado OpenSSL y se niega a mezclarlo con un árbol no vacío. Recuperar en destino controlado y validar fingerprints/series antes de volver a emitir.

Pruebas criptográficas efímeras ejecutadas con passphrase aleatorio de test fuera de logs/Git: init, CA cifrada, CSR, emisión 90 días, SAN/CN, verificación, renovación de pareja cliente, CRL, revocación, rechazo CRL, backup cifrado y firmado y restore. Resultado `PKI_SELFTEST=PASS` y `PKI_DOCKER_LIFECYCLE=PASS`. Ningún material de prueba permanece en el repositorio.

## Cierre F4C: orden ejecutable tras aprobar permisos y custodia

1. Renovar SSO; confirmar `aws sts get-caller-identity` = `549509005555`. Confirmar el rol Provisioner, el rol CFN, la política del rol y la ausencia de permisos fuera del alcance. Ejecutar Access Analyzer y simulaciones ahora habilitadas.
2. Crear y revisar (sin ejecutar) el Change Set inicial runtime. Confirmar solo anchor, profile y rol runtime, ambos flags false, sesión 900 s, policy ARN exacta y trust CN/SAN/anchor previstos. Solicitar aprobación de ejecución.
3. Tras aprobación, ejecutar y verificar los recursos. Importar y comprobar CRL mientras anchor/profile siguen apagados. Instalar CA/cert/key en un directorio de runtime nuevo con permisos restrictivos; el backend monta solo archivos de cliente y CA pública.
4. Tras autorización de prueba, habilitar por el Change Set reservado. Usar [`scripts/test-build-intel-runtime-aws.sh`](../scripts/test-build-intel-runtime-aws.sh) con la guarda `--authorized-f4c2` y variables/documentación existente. Confirmar STS del rol exacto, 900 s, al menos dos emisiones en un mismo proceso y una escritura/consulta sintética contra tabla/GSI existentes. No modificar la tabla ni límites.
5. Ejecutar fase DataTester separada para borrar y verificar solo claves sintéticas del manifiesto. Comprobar ausencia y convergencia del GSI.
6. Pruebas negativas de certificado/clave/CA incorrecta, vencimiento, CN/SAN, revocación/CRL y anchor/profile apagados con harness existente; comprobar rechazo antes de DynamoDB. No repetir F4B.4.
7. Deshabilitar anchor y profile por Change Set reservado; confirmar `Enabled=false` y rechazo de CreateSession. Conservar capturas/evidencia sin credenciales. Cerrar F4C; F5A puede avanzar con runtime validado.

Mantener API/DynamoDB de Build Intelligence deshabilitadas, #114 como bloqueo de datos Riot reales, sesiones de 900 segundos, sin ingesta/backfill/API pública y sin modificar servicios 8080–8082.

## Intervenciones humanas aplazadas a #155

Estas acciones no forman parte de la prioridad activa. Cuando el PO retome #155:

1. Administrador IAM Identity Center: revisar y desplegar la plantilla v5 con cambios exactamente esperados; renovar SSO/confirmar permisos posteriores. Este es el único paso administrativo para el Provisioner.
2. Custodio/PO en `worker-1`: si no está creado, inicializar el árbol vacío; ejecutar `init-ca` en TTY; conservar passphrase fuera de sistemas/logs; completar al menos un respaldo cifrado fuera del servidor.
3. Propietario AWS/PO: aprobar el Change Set runtime inicial y, en una autorización posterior, la ventana de pruebas/habilitación; aprobar el cambio final de apagado. No hay despliegues autorizados por este paquete.
