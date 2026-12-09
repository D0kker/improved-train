# PKI del runtime F4C en Development

El [Compose autónomo](../docker-compose.build-intel.yml) ejecuta solo la API
como usuario `app`, sin publicar puertos en el host. La API de builds y la
persistencia DynamoDB tienen sus flags en `false`. El perfil, el certificado
cliente y la clave cliente se montan como archivos de solo lectura en
`/run/build-intel`. AWS IAM Roles Anywhere emite sesiones temporales mediante
`credential_process`. El helper oficial 1.8.6 se instala en
`/usr/local/bin/aws_signing_helper` y el build verifica el SHA-256 oficial
para `linux/amd64` o `linux/arm64`.
[Documentación del helper de AWS](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/credential-helper.html)

## Emisión y custodia

- Cuenta `549509005555`, región `us-east-1`, rol IAM
  `improved-train-builds-runtime-dev` y perfil local `improved-train-runtime`.
- El certificado cliente usa exactamente el subject
  `CN=improved-train-builds-runtime-dev` y un solo SAN URI
  `spiffe://improved-train/dev/worker-1/build-runtime`. Los parámetros
  `RuntimeCertificateCommonName` y `RuntimeCertificateSanUri` de IaC deben
  tener esos valores para este workload. La política de confianza compara
  ambos con los atributos del certificado. [Identidad IaC](BUILD_INTELLIGENCE_F4C_PROVISIONING.md)
- Usa una CA dedicada, con su clave privada custodiada por el emisor fuera del
  host y del stack. Entrega únicamente el PEM público de la CA al responsable
  del trust anchor. Para este procedimiento, la CA del anchor firma
  directamente el certificado cliente.
- Cuando se autorice la emisión real, genera la clave cliente en el host del
  workload, fuera del repositorio, con `umask 077`. Entrega al emisor solo el
  CSR. Solicita X.509 v3, `basicConstraints = critical,CA:FALSE`,
  `keyUsage = critical,digitalSignature`, el SAN URI acordado, SHA-256 o
  superior y una vigencia corta compatible con la ventana de rotación. La
  CA requiere `CA:TRUE` y `keyCertSign`.
  [Requisitos de certificados de AWS](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/trust-model.html)

## Preparar los mounts

Usa un usuario de servicio de Linux con grupo primario dedicado y distinto de
root. Prepara una carpeta padre privada en el host Docker, fuera del checkout
y sus copias. El script requiere Bash, Git, OpenSSL 3 y herramientas GNU.
Usa el ARN exacto del anchor y el del perfil entregados por el responsable de
IaC. Comprueba que `RuntimeRoleArn` coincide con el rol de la sección anterior.

```bash
scripts/prepare-build-intel-runtime.sh \
  /ruta/privada/runtime-v1 /ruta/privada/ca.crt \
  /ruta/privada/emitido.crt /ruta/privada/workload.key \
  spiffe://improved-train/dev/worker-1/build-runtime \
  "$TRUST_ANCHOR_ARN" "$PROFILE_ARN"
```

La clave de entrada debe tener modo `0400` o `0600`. El script comprueba la
cadena, la identidad del certificado y la coincidencia de la clave. Requiere
un destino nuevo. Lo crea con modo `0700` y prepara tres archivos `0440`
para el grupo primario. Compose añade ese GID al usuario `app`; el directorio
completo queda fuera de los mounts. Conserva el perfil y la PKI bajo custodia
del operador y revisa los permisos efectivos del GID en el host del daemon.

Copia al shell los dos `export` que imprime el script para
`BUILD_INTEL_PKI_DIR` y `BUILD_INTEL_PKI_GID`. El perfil AWS tiene una sola
sección `[profile improved-train-runtime]` con `region = us-east-1` y
`credential_process` como únicos campos. El comando usa las rutas internas
de los mounts. El contenedor recibe el perfil y la pareja cliente. La clave de
la CA queda en custodia del emisor. Usa la salida del helper exclusivamente
desde el SDK para mantener las credenciales de sesión en memoria.

```bash
docker compose --env-file /dev/null -f docker-compose.build-intel.yml config --quiet
docker compose --env-file /dev/null -f docker-compose.build-intel.yml build api
```

## Validación y una futura prueba AWS

```bash
scripts/test-build-intel-runtime-pki.sh
```

La prueba usa una CA y un certificado efímeros, con vigencia de un día y ARN
ficticios. Verifica que se rechacen un SAN incorrecto y una clave incongruente.
Arranca un contenedor local desechable con la red deshabilitada y comprueba el
usuario no root, los tres mounts de solo lectura, la lectura y firma local
por el helper, y HTTP 200 en `/health/ready`. El script retira el contenedor,
la etiqueta local de prueba y los archivos temporales al salir.

Para una futura prueba AWS autorizada y aislada, usa un proyecto Compose
dedicado con el material emitido y `BUILD_INTEL_PROBE_ENABLED=true`. Mantén
ambos flags de funcionalidad en `false`. Consulta `/health/ready` desde
dentro del contenedor. Esa prueba debe comprobar emisión de sesión, identidad
STS y acceso a `DescribeTable` en Development. La validación local deja
pendiente esa comprobación de extremo a extremo.

## Rotación e incidente

Emite una pareja nueva antes de que venza el certificado y prepárala en
otro directorio versionado. En la ventana autorizada, cambia
`BUILD_INTEL_PKI_DIR` al nuevo directorio y recrea el contenedor para
reemplazar los mounts. Conserva temporalmente la versión anterior bajo
custodia mientras verificas la nueva. Si la anterior sigue vigente, autorizada
y sin compromiso, puedes volver al directorio anterior recreando el
contenedor. Retira el material anterior una vez verificado el cambio.

Ante compromiso, suspende el uso del material afectado y coordina la
revocación con el custodio PKI y el propietario de AWS. Confirma que AWS
Roles Anywhere tiene una CRL vigente configurada para el anchor, o coordina
la deshabilitación del anchor o perfil si es necesario contener la emisión.
Coordina también la invalidación de sesiones activas con el propietario del
rol. [Revocación en IAM Roles Anywhere](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/trust-model.html#revocation)

## Operación de la CA dedicada

Usar una CA emisora dedicada y sin subordinadas para Development. Política
candidata de vigencia: CA de dos años y certificados cliente de 30 días.
Renovar el cliente desde el día 20 y alertar a 14, 7 y 3 días del vencimiento.
El custodio debe guardar la clave de CA cifrada en almacenamiento offline,
con respaldo cifrado y acceso separado del host. Respaldar en cada emisión o
revocación el certificado de CA, base de datos de emisión, números de serie,
contador CRL y políticas de OpenSSL. Verificar recuperación con material
efímero y revisar la vigencia de la CA con 90 días de margen.

Tras autorizar la emisión, generar un CSR en worker-1 sin desplegar aún la
aplicación. El emisor debe validar la solicitud fuera de banda y fijar los
valores del certificado en su perfil de emisión.

```sh
umask 077
openssl req -new -newkey rsa:3072 -noenc -sha256 \
  -subj /CN=improved-train-builds-runtime-dev \
  -keyout workload.key -out workload.csr
```

Ejemplo de configuración en el directorio **offline** del custodio. Crear
`issued/` e `index.txt` vacíos una sola vez e inicializar `serial` y `crlnumber`
a `1000`. Para una CA nueva generar una clave cifrada RSA 4096 con
`openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:4096 -aes-256-cbc -out ca.key`
y el certificado público con
`openssl req -new -x509 -sha256 -days 730 -config ca.cnf -key ca.key -out ca.crt`.

```ini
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
```

El custodio revisa `openssl req -in workload.csr -verify -noout -subject`
y firma solo si el CN coincide y el solicitante es el operador autorizado.
Ejecutar `openssl ca -config ca.cnf -in workload.csr -out workload.crt -notext`.
Registrar serie, huella y expiración. Para revocar, usar
`openssl ca -config ca.cnf -revoke certificado-afectado.crt -crl_reason keyCompromise`
y `openssl ca -config ca.cnf -gencrl -out ca.crl`. Un operador autorizado
importa o actualiza la CRL en IAM Roles Anywhere asociada al anchor y confirma
que está habilitada y que el certificado revocado ya no obtiene sesión.
Renovar la CRL antes de su vencimiento. Si la CA está comprometida, deshabilitar
el anchor, revocar sesiones del rol y reemplazar la CA, el anchor y el
certificado cliente con una nueva cadena. [Revocación y confianza en AWS](https://docs.aws.amazon.com/rolesanywhere/latest/userguide/trust-model.html).
