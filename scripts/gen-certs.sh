#!/bin/sh
# Creates a local development CA and server certificates for the Api and the Agent (ADR-10).
# Usage: gen-certs.sh [output-dir]. Runs inside docker compose, so no OpenSSL is needed on the host.
set -eu

OUT="${1:-./certs}"
mkdir -p "$OUT"
cd "$OUT"

if [ -f ca.crt ] && [ -f api.crt ] && [ -f api.key ] && [ -f agent.crt ] && [ -f agent.key ]; then
  echo "Certificates already exist; nothing to do."
  exit 0
fi

openssl req -x509 -newkey rsa:2048 -nodes -days 825 \
  -keyout ca.key -out ca.crt -subj "/CN=FieldEvents Local Dev CA" \
  -addext "keyUsage=critical,keyCertSign,cRLSign"

issue() {
  name="$1"
  openssl req -newkey rsa:2048 -nodes -keyout "$name.key" -out "$name.csr" -subj "/CN=$name"
  cat > "$name.ext" <<EXT
basicConstraints=CA:FALSE
keyUsage=critical,digitalSignature,keyEncipherment
extendedKeyUsage=serverAuth
subjectAltName=DNS:$name,DNS:localhost,IP:127.0.0.1
subjectKeyIdentifier=hash
authorityKeyIdentifier=keyid
EXT
  openssl x509 -req -in "$name.csr" -CA ca.crt -CAkey ca.key -CAcreateserial \
    -days 825 -out "$name.crt" -extfile "$name.ext"
  rm "$name.csr" "$name.ext"
}

issue api
issue agent

# The CA key is discarded: nobody can issue more certificates under a CA that a developer trusted.
rm -f ca.key ca.srl
# Readable by the non-root container user. Development certificates only.
chmod 644 ca.crt api.crt api.key agent.crt agent.key
echo "Certificates created in $OUT"
