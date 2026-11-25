#!/bin/sh
set -eu

if [ -z "${TELEGRAM_BOT_TOKEN:-}" ] || [ -z "${TELEGRAM_ALLOWED_USERS:-}" ]; then
    echo "ERROR: configura CLIENT_TELEGRAM_BOT_TOKEN y CLIENT_TELEGRAM_ALLOWED_USERS en .env.local antes de levantar el perfil 'client'." >&2
    exit 1
fi

cp /opt/client-bootstrap/config.yaml /opt/data/config.yaml
cp /opt/client-bootstrap/SOUL.md /opt/data/SOUL.md
chmod 0644 /opt/data/config.yaml /opt/data/SOUL.md
exec /opt/hermes/docker/entrypoint-dispatch.sh "$@"
