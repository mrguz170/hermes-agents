#!/bin/sh
set -eu

missing=0
for var in WHATSAPP_CLOUD_PHONE_NUMBER_ID WHATSAPP_CLOUD_ACCESS_TOKEN WHATSAPP_CLOUD_APP_SECRET WHATSAPP_CLOUD_VERIFY_TOKEN; do
    eval "value=\${$var:-}"
    if [ -z "$value" ]; then
        echo "ERROR: configura $var en .env.local antes de levantar el perfil 'client'." >&2
        missing=1
    fi
done

if [ "$missing" -ne 0 ]; then
    exit 1
fi

allow_all=$(printf '%s' "${WHATSAPP_CLOUD_ALLOW_ALL_USERS:-}" | tr '[:upper:]' '[:lower:]')
dm_policy=$(printf '%s' "${WHATSAPP_CLOUD_DM_POLICY:-allowlist}" | tr '[:upper:]' '[:lower:]')
allow_all_opted_in=0
case "$allow_all" in
    true|1|yes) allow_all_opted_in=1 ;;
esac

if [ "$dm_policy" = "open" ] && [ "$allow_all_opted_in" -eq 0 ]; then
    echo "ERROR: WHATSAPP_CLOUD_DM_POLICY=open requiere WHATSAPP_CLOUD_ALLOW_ALL_USERS=true como confirmación explícita." >&2
    exit 1
fi

if [ "$allow_all_opted_in" -eq 0 ] && \
    { [ "$dm_policy" = "allowlist" ] || [ -z "$dm_policy" ]; } && [ -z "${WHATSAPP_CLOUD_ALLOWED_USERS:-}" ]; then
    echo "ERROR: define WHATSAPP_CLOUD_ALLOWED_USERS o abre explícitamente con WHATSAPP_CLOUD_DM_POLICY=open y WHATSAPP_CLOUD_ALLOW_ALL_USERS=true." >&2
    exit 1
fi

cp /opt/client-bootstrap/config.yaml /opt/data/config.yaml
cp /opt/client-bootstrap/SOUL.md /opt/data/SOUL.md
chmod 0644 /opt/data/config.yaml /opt/data/SOUL.md
exec /opt/hermes/docker/entrypoint-dispatch.sh "$@"
