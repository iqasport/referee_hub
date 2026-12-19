#!/bin/sh
set -eu

certbot certonly --standalone --non-interactive --agree-tos \
  --email "${CERTBOT_EMAIL}" --cert-name "${TLS_CERT_NAME}" \
  -d "${APP_DOMAIN}" --keep-until-expiring

while :; do
  if ! certbot renew --standalone --non-interactive; then
    echo "Certbot renewal failed; it will retry in 12 hours." >&2
  fi
  sleep 12h
done
