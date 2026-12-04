#!/bin/sh
set -eu

variant="${CLIENT_SOUL_VARIANT:-}"

missing=0
require_var() {
    eval "value=\${$1:-}"
    if [ -z "$value" ]; then
        echo "ERROR: configura $1 en .env.local antes de levantar el perfil cliente seleccionado." >&2
        missing=1
    fi
}

if [ "$variant" = "comitiva" ]; then
    for var in TELEGRAM_BOT_TOKEN TELEGRAM_ALLOWED_USERS CLIENT_CORE_API_KEY; do
        require_var "$var"
    done
else
    for var in WHATSAPP_CLOUD_PHONE_NUMBER_ID WHATSAPP_CLOUD_ACCESS_TOKEN WHATSAPP_CLOUD_APP_SECRET WHATSAPP_CLOUD_VERIFY_TOKEN CLIENT_CORE_API_KEY; do
        require_var "$var"
    done
fi

if [ "$missing" -ne 0 ]; then
    exit 1
fi

if [ "${#CLIENT_CORE_API_KEY}" -lt 32 ]; then
    echo "ERROR: CLIENT_CORE_API_KEY debe tener al menos 32 caracteres." >&2
    exit 1
fi

if [ "$variant" != "comitiva" ]; then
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
fi

config_template=config.yaml
soul_template=SOUL.md
if [ "$variant" = "demo" ]; then
    echo "ERROR: la variante demo fue retirada y ya no es desplegable." >&2
    exit 1
elif [ "$variant" = "comitiva" ]; then
    config_template=config-comitiva.yaml
    soul_template=SOUL_COMITIVA.md
fi

cp "/opt/client-bootstrap/$config_template" /opt/data/config.yaml
cp "/opt/client-bootstrap/$soul_template" /opt/data/SOUL.md
chmod 0644 /opt/data/config.yaml /opt/data/SOUL.md
exec /opt/hermes/docker/entrypoint-dispatch.sh "$@"
