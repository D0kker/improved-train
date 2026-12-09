FROM alpine:3.25.0@sha256:69447917796609cfd4bc55d0e4989e311549510ca3c5ee4eb768e25dce5f78bc

ARG OPENSSL_APK_VERSION=3.5.10-r0
RUN apk add --no-cache "openssl=${OPENSSL_APK_VERSION}" \
    && addgroup -S -g 10001 pki \
    && adduser -S -D -H -u 10001 -G pki pki \
    && mkdir -p /pki /opt/pki \
    && chown 10001:10001 /pki

COPY --chown=10001:10001 ca.cnf /opt/pki/ca.cnf
COPY --chown=10001:10001 pki-container.sh /usr/local/bin/pki
RUN chmod 0444 /opt/pki/ca.cnf && chmod 0555 /usr/local/bin/pki

LABEL org.opencontainers.image.title="improved-train-pki" \
      org.opencontainers.image.version="1.0.0" \
      org.opencontainers.image.description="Offline OpenSSL CA and workload certificate operations for F4C Development"

USER 10001:10001
WORKDIR /pki
ENTRYPOINT ["/usr/local/bin/pki"]
CMD ["help"]
