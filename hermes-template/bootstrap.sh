#!/bin/sh
set -eu

cp /opt/owner-bootstrap/config.yaml /opt/data/config.yaml
cp /opt/owner-bootstrap/SOUL.md /opt/data/SOUL.md
chmod 0644 /opt/data/config.yaml /opt/data/SOUL.md
exec /opt/hermes/docker/entrypoint-dispatch.sh "$@"
