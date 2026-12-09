# F4C.2 — Revisión de runtime y runbook PKI para el PO

**Estado al 2026-12-09.** Revisión local aprobada sobre la base 2062da7. Pendientes la aprobación del PO, la ceremonia de CA y las pruebas en AWS. Alcance propuesto para worker-1 en Development, cuenta 549509005555, región us-east-1. Mantener BuildIntelligence__Api__Enabled y BuildIntelligence__DynamoDb__Enabled en false durante toda la validación. #114 mantiene bloqueadas la ingesta real, el backfill y la API pública.

## Contrato del template runtime

| Recurso | Semántica esperada |
| --- | --- |
| RuntimeTrustAnchor | CERTIFICATE_BUNDLE con un solo PEM público de CA de hasta 4096 bytes. Enabled depende de EnableRuntimeIdentity, cuyo valor predeterminado es la cadena false. |
| RuntimeRole | improved-train-builds-runtime-dev confía en rolesanywhere.amazonaws.com con sts:AssumeRole, sts:SetSourceIdentity y sts:TagSession. Exige en conjunto el ARN canónico del anchor, cuenta 549509005555, CN improved-train-builds-runtime-dev y URI spiffe://improved-train/dev/worker-1/build-runtime. |
| RuntimeProfile | Solo el rol dedicado. Mapea x509Subject/CN y x509SAN/URI, fija sesiones de 900 s, rechaza nombres de sesión personalizados y comparte la condición Enabled del anchor. |
| Política administrada | improved-train-builds-runtime-dev concede DescribeTable y PutItem sobre improved-train-builds-dev, y Query sobre la tabla y el índice by-build-dimension. La versión efectiva de la política puede cambiar independientemente del stack de identidad. |

AWS deriva SourceArn y SourceAccount del anchor y mapea el primer SAN URI. El perfil de emisión y el preparador exigen un solo SAN URI. El trust del rol vincula el anchor. El propietario AWS debe verificar que solo el perfil F4C incluya el rol y restringir quién puede asociarlo a otros perfiles para sostener el límite de 900 s. [Plantilla de identidad](../infrastructure/aws/build-intelligence-roles-anywhere.yaml), [plantilla de datos](../infrastructure/aws/build-intelligence.yaml), [confianza](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/trust-model.html), [mapeo](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/attribute-mapping-and-trust-policy.html) y [duración efectiva](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/authentication-create-session.html).

### Nombres y rol de ejecución

La propuesta IAM condiciona CreateChangeSet al nombre exacto y al RoleArn de la petición. Tanto CREATE como UPDATE deben pasar explícitamente --role-arn arn:aws:iam::549509005555:role/improved-train-runtime-identity-dev-cfn-execution. Verificar que el nombre anterior ya no esté pendiente antes de reutilizarlo. Para recuperar UPDATE_ROLLBACK_FAILED, la propuesta también exige el RoleArn explícito en continue-update-rollback. La comprobación del rol provisionado y sus permisos efectivos sigue pendiente. [Propuesta IAM F4C.2](../infrastructure/aws/build-intelligence-f4c2-permission-set.candidate.json).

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

## Ceremonia de CA y emisión tras aprobación

El PO debe confirmar al custodio PKI y su suplente, al operador de worker-1 y al propietario AWS que ejecutará IaC, publicará la CRL y responderá a incidentes. Aprobar la política y la ventana antes de generar la CA real.

- CA de Development dedicada, autofirmada y sin subordinadas. RSA 4096 cifrada, SHA-256 y 730 días. Custodiar offline la clave y sus respaldos cifrados, separados de worker-1. Respaldar certificado, perfil, base de emisión, serial y contador CRL tras cada mutación. Ensayar recuperación aislada con material efímero y preservar series y revocaciones al restaurar.
- Clave cliente RSA 3072 nueva por emisión, generada en el host del workload en un directorio privado fuera del checkout. El operador entrega solo el CSR. El custodio valida fuera de banda al solicitante y fija las extensiones según el perfil de emisión. El cliente dura 30 días, contiene solo el CN y SAN establecidos y lo firma directamente la CA. Acotar el vencimiento a la vigencia de la CA.
- CRL directa del mismo emisor, de 14 días. Publicar la CRL inicial con el anchor apagado y verificar que queda habilitada para ese anchor. Publicar cada revocación de inmediato y renovar la CRL siete días antes de nextUpdate. AWS sigue usando una CRL importada después de esa fecha, por lo que el operador verifica la publicación. La CRL se opera por separado del stack. [Revocación](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/trust-model.html#revocation), [importación](https://docs.aws.amazon.com/rolesanywhere/latest/APIReference/API_ImportCrl.html) y [actualización](https://docs.aws.amazon.com/rolesanywhere/latest/APIReference/API_UpdateCrl.html).

Tras la aprobación, en un directorio offline nuevo con modo 0700 y umask 077, inicializar issued/ e index.txt vacíos y escribir 1000 en serial y crlnumber. Guardar el perfil como ca.cnf.

~~~ini
[ req ]
distinguished_name = ca_subject
prompt = no
x509_extensions = ca_extensions

[ ca_subject ]
CN = Improved Train Build Intelligence Development CA

[ ca_extensions ]
basicConstraints = critical,CA:TRUE,pathlen:0
keyUsage = critical,keyCertSign,cRLSign
subjectKeyIdentifier = hash

[ ca ]
default_ca = issuer

[ issuer ]
database = ./index.txt
new_certs_dir = ./issued
certificate = ./ca.crt
private_key = ./ca.key
serial = ./serial
crlnumber = ./crlnumber
default_md = sha256
default_days = 30
default_crl_days = 14
policy = workload_subject
copy_extensions = none
x509_extensions = workload_extensions
unique_subject = no

[ workload_subject ]
commonName = supplied

[ workload_extensions ]
basicConstraints = critical,CA:FALSE
keyUsage = critical,digitalSignature
subjectAltName = URI:spiffe://improved-train/dev/worker-1/build-runtime
subjectKeyIdentifier = hash
authorityKeyIdentifier = keyid:always
~~~

~~~bash
# Custodio, en el directorio offline inicializado.
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:4096 -aes-256-cbc -out ca.key
openssl req -new -x509 -sha256 -days 730 -config ca.cnf -key ca.key -out ca.crt
openssl x509 -in ca.crt -noout -fingerprint -sha256 -dates
test "$(wc -c < ca.crt)" -le 4096
~~~

~~~bash
# Operador de worker-1, en un directorio privado nuevo por emisión.
umask 077
openssl req -new -newkey rsa:3072 -noenc -sha256 \
  -subj /CN=improved-train-builds-runtime-dev \
  -keyout workload.key -out workload.csr
~~~

~~~bash
# Custodio, con el CSR validado y el subject confirmado.
openssl req -in workload.csr -verify -noout -subject -nameopt RFC2253
openssl x509 -in ca.crt -noout -checkend 2592000
openssl ca -config ca.cnf -in workload.csr -out workload.crt -notext
openssl verify -x509_strict -auth_level 2 -verify_depth 0 -trusted ca.crt workload.crt
openssl x509 -in workload.crt -noout -serial -fingerprint -sha256 -dates -subject \
  -ext basicConstraints,keyUsage,subjectAltName
openssl ca -config ca.cnf -gencrl -out ca.crl
openssl crl -in ca.crl -CAfile ca.crt -noout -lastupdate -nextupdate -crlnumber
~~~

Registrar serie, vigencia, huellas, operador y aprobación. Entregar el PEM público al propietario AWS y el certificado cliente al operador. Mantener claves, contraseñas y credenciales temporales fuera de Git y de los registros.

## Aprovisionamiento y pruebas autorizadas

1. Verificar STS del operador con improved-train-personal y la cuenta esperada. Revisar y ejecutar por separado f4c-runtime-identity-dev-initial con CAPABILITY_NAMED_IAM, EnableRuntimeIdentity=false y el RoleArn explícito de la tabla anterior. Confirmar TrustAnchorArn, ProfileArn y RuntimeRoleArn. Importar la CRL inicial y comprobar su estado antes de habilitar. [Preparación del CREATE](BUILD_INTELLIGENCE_F4C_RUNTIME.md#changeset-candidato-para-revisión) y [permisos candidatos](BUILD_INTELLIGENCE_F4C_PROVISIONING.md).
2. Ejecutar el preparador como usuario de servicio con GID dedicado, clave de entrada 0400 o 0600 y destino nuevo fuera del checkout. Proporcionar CA pública, certificado, clave, SAN y los ARN canónicos de anchor y perfil. Confirma cadena, identidad y coincidencia de clave, y prepara los tres mounts de solo lectura para app. [Preparador](../scripts/prepare-build-intel-runtime.sh) y [argumentos y variables de Compose](BUILD_INTELLIGENCE_F4C_PKI.md#preparar-los-mounts).
3. Usar el procedimiento IaC de abajo con valor true y el nombre f4c-runtime-identity-dev-enable. Verificar ambos Enabled tras UPDATE_COMPLETE. Levantar solo el proyecto Compose candidato con BUILD_INTEL_PROBE_ENABLED=true y sin puertos publicados. Ejecutar /usr/local/bin/build-intel-readiness dentro del contenedor. HTTP 200 con sonda activa exige sesión del rol esperado verificada por STS y DescribeTable sobre el ARN exacto de la tabla ACTIVE. Registrar hora UTC, rol esperado y resultado. Si CloudTrail está disponible, se puede añadir la correlación de CreateSession con la serie como evidencia complementaria. La salida directa de credential-process contiene credenciales y queda reservada al SDK. [Compose aislado](../docker-compose.build-intel.yml) y [CloudTrail](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/logging-using-cloudtrail.html).

### Validaciones negativas

| Caso | Evidencia requerida |
| --- | --- |
| Perfil ausente, clave incongruente, cadena ajena o certificado vencido | Probar primero el rechazo local. Con sonda activa, exigir HTTP 503 cuando el contenedor arranca y puede ejecutar el check. Registrar un fallo de mount o arranque donde ocurra. |
| CN o SAN incorrectos | Usar dos controles independientes, del mismo emisor, con firma, clave y vigencia válidas. El preparador debe rechazarlos. Para comprobar el trust de AWS usar mounts de prueba aislados y autorizados, mismo anchor, perfil y rol, y solo la sonda. Exigir rechazo de emisión y 503 para cada uno, con 200 del control válido en la misma ventana. |
| Certificado revocado | Demostrar primero emisión con un certificado de prueba. Revocar su serie y publicar y habilitar la CRL actualizada. Con un proceso fresco, comprobar rechazo de emisión y 503, con 200 del certificado operativo. |
| Sesión de rol o cuenta STS distinta | Usar un doble de STS y comprobar el rechazo antes de firmar DynamoDB. |
| Anchor y perfil apagados | Con ambos Enabled=false, un proceso nuevo con pareja previamente válida y sonda activa debe devolver 503 por rechazo de CreateSession. Confirmar red y hora correctas. |

Los controles de CN y SAN requieren excepción de emisión aprobada por el custodio, una clave distinta y vigencia de un día. Cambiar solo el atributo bajo prueba. Registrar series, revocar los controles y retirar sus claves al terminar. Atribuir cada rechazo al control que se prueba y registrar el resultado sin credenciales.

### Renovación y reversión de material

- **Sesión de 900 s.** Exigir al menos dos emisiones totales verificadas por STS en el mismo proceso, la inicial y una renovada. El SDK intenta renovar con dos minutos de anticipación. Tras autorización, ejecutar [el harness AWS](../scripts/test-build-intel-runtime-aws.sh) con `--authorized-f4c2`, `BUILD_INTEL_PKI_DIR`, `BUILD_INTEL_PKI_GID` y `BUILD_INTEL_AWS_ROLE` con el nombre exacto del rol DataTester. El test consulta el GSI cada 30 s y exige una consulta exitosa con la sesión renovada antes de su límite de 20 min. Registrar los ordinales de sesión, verificación UTC, expiraciones y resultado de la consulta. CloudTrail es evidencia complementaria.
- **Limpieza de la prueba AWS.** El harness primero retira el contenedor que usó el rol runtime y después invoca una fase separada en el host con el perfil `improved-train-data-tester`. Esa fase elimina solo las claves sintéticas del manifiesto y verifica ausencia y convergencia del GSI. Si falla, conservar el manifiesto y usar la [recuperación documentada](BUILD_INTELLIGENCE_F4C2_STATUS.md#escenario-ejecutable-preparado) tras confirmar que el contenedor terminó.
- **Cliente de 30 días.** Iniciar a T−14, instalar a más tardar a T−7 y escalar a T−3 si sigue pendiente. Generar nueva pareja, verificar cadena y preparar otro directorio versionado. Cambiar BUILD_INTEL_PKI_DIR y recrear solo api en el proyecto candidato. Confirmar readiness con los mounts de la nueva pareja y repetir el criterio de dos emisiones en el mismo proceso. Registrar la serie del certificado montado. Conservar la pareja anterior durante la ventana de rollback. Solo volver a ella si sigue vigente, autorizada, sin revocación ni sospecha de compromiso y encadena al anchor efectivo. Tras el éxito, revocar la pareja anterior, publicar la CRL y retirar la clave.
- **CA de 730 días.** Iniciar a T−90 y prever una ventana de interrupción para el único anchor. Preparar CA, pareja y CRL nuevas. Deshabilitar por IaC. Revisar un Change Set separado para actualizar solo el PEM del anchor, con ambos recursos apagados. Verificar huella y ARN efectivos, publicar la CRL de la CA nueva, preparar los mounts y habilitar por otro Change Set. Repetir las pruebas. La vuelta a la CA previa requiere el mismo flujo con PEM, CRL y pareja vigentes y confiables. Ante compromiso, mantener el apagado hasta aprobar el reemplazo.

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
- Pendientes en AWS la suficiencia del rol de ejecución, la comparación del Change Set efectivo, CRL, negativas remotas, renovación de sesiones y apagado. La decisión del PO debe registrar responsables, ventana y autorización de ceremonia y prueba en Development.
