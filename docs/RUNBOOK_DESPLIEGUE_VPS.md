# Runbook — despliegue del plano dueño en VPS (etapa 1)

> Creado 28-nov-2026. Objetivo: publicar **únicamente** postgres + core-api +
> agente del dueño (Telegram) en el VPS, sin agentes de cliente ni puertos
> públicos. Público objetivo: el operador de Hermes (no requiere experiencia
> previa en Docker). Cada paso incluye su verificación — no avances si la
> verificación falla.

## 0. Datos que necesitas a la mano antes de empezar

| Dato | De dónde sale |
|---|---|
| IP pública del VPS | Panel del proveedor de hosting |
| Usuario y contraseña/llave SSH | Panel del proveedor (normalmente `root` inicial) |
| Acceso al repo GitHub `mrguz170/hermes-agents` | Si es privado: token de acceso personal (PAT) con permiso de lectura, o deploy key |
| El archivo `infra/.env.local` de tu máquina local | Ya existe, tiene los secretos reales. **Nunca** se sube a git |

## 1. Conexión y endurecimiento mínimo del VPS

Desde tu máquina Windows (PowerShell sirve, trae OpenSSH):

```powershell
ssh root@IP_DEL_VPS
```

Ya dentro del VPS:

```bash
apt update && apt upgrade -y

# Usuario no-root para operar
adduser hermes
usermod -aG sudo hermes

# Firewall: sólo SSH entra; nada más se expone en esta etapa
apt install -y ufw
ufw default deny incoming
ufw default allow outgoing
ufw allow OpenSSH
ufw enable    # confirma con 'y'
ufw status    # debe mostrar sólo OpenSSH ALLOW
```

**Verificación (hazla SIN cerrar la ventana de root — es tu salvavidas):**

1. En tu Windows abre una **PowerShell nueva** y ejecuta `ssh hermes@IP_DEL_VPS`.
2. La primera vez pregunta *"Are you sure you want to continue connecting?"*
   → escribe `yes`. Luego pide la contraseña: es la que pusiste en `adduser`.
   **Al escribirla no se ve nada en pantalla — es normal en Linux.**
3. Si el prompt cambia a `hermes@...` (ya no dice `root`), confirma con:
   - `whoami` → responde `hermes`
   - `sudo whoami` → pide la contraseña otra vez y responde `root`
4. Si ambas pasan: trabaja siempre como `hermes` y ya puedes cerrar la ventana
   de root. Si no entras (acceso denegado), desde la ventana de **root** corre
   `passwd hermes` para reasignar la contraseña y reintenta.

## 2. Instalar Docker

```bash
curl -fsSL https://get.docker.com | sudo sh
sudo usermod -aG docker hermes
exit          # vuelve a entrar por SSH para que tome el grupo
```

**Verificación:** `docker version` y `docker compose version` responden sin
`sudo` y sin error.

## 3. Clonar el repositorio

Si el repo es público:

```bash
git clone https://github.com/mrguz170/hermes-agents.git
```

Si es privado, usa el PAT como contraseña cuando lo pida:

```bash
git clone https://github.com/mrguz170/hermes-agents.git
# Username: tu-usuario-github
# Password: el PAT (no tu contraseña real)
```

**Verificación:** `ls hermes-agents/infra/docker-compose.phase1.yml` existe.

> Nota: se clona `main` (la rama por defecto), que es la referencia desplegable.

## 4. Copiar los secretos (.env.local)

En tu máquina Windows (PowerShell), desde la carpeta del repo local:

```powershell
scp infra\.env.local hermes@IP_DEL_VPS:~/hermes-agents/infra/.env.local
```

En el VPS, protégelo:

```bash
chmod 600 ~/hermes-agents/infra/.env.local
```

**Verificación:** `ls -la ~/hermes-agents/infra/.env.local` muestra permisos
`-rw-------` y el archivo tiene contenido (`wc -l` > 10 líneas).

## 5. Levantar el plano dueño

```bash
cd ~/hermes-agents/infra
docker compose -f docker-compose.phase1.yml --env-file .env.local up -d --build
```

El primer build tarda varios minutos (compila el Core .NET dentro de Docker).
**Sin perfiles**: arrancan exactamente `postgres-db`, `core-seed`, `core-api` y
`hermes-owner`. Nada de clientes, demo ni túneles.

**Verificaciones en orden:**

```bash
# 1. Los 4 servicios esperados arriba (core-seed puede salir como exited 0, es normal: es de un solo uso)
docker compose -f docker-compose.phase1.yml --env-file .env.local ps

# 2. El seed corrió sin error (busca errores de key < 32 caracteres)
docker compose -f docker-compose.phase1.yml --env-file .env.local logs core-seed | tail -5

# 3. El Core responde salud (sólo localhost, por diseño)
curl -s localhost:5080/health && echo "" && curl -s localhost:5080/ready

# 4. El agente está corriendo y no reinicia en loop
docker compose -f docker-compose.phase1.yml --env-file .env.local logs hermes-owner | tail -10
```

## 6. Ensayo end-to-end del plano dueño (la prueba que importa)

1. En Telegram, escríbele a tu bot del dueño: **"¿cuál es el consumo del mes?"**
2. El agente debe responder usando `get_usage` (aunque salga vacío/cero, lo
   importante es que piensa, llama al Core y contesta).
3. Si no responde en 1 minuto: revisar `TELEGRAM_BOT_TOKEN` y que tu ID de
   Telegram esté en `TELEGRAM_ALLOWED_USERS` del `.env.local` — es la causa #1
   de silencio del bot.

## 7. Acceso al dashboard (opcional, por túnel SSH)

El dashboard quedó en `127.0.0.1:9119` del VPS — inaccesible desde internet por
diseño. Para verlo, desde tu Windows:

```powershell
ssh -L 9119:localhost:9119 hermes@IP_DEL_VPS
```

y abre `http://localhost:9119` en el navegador (usuario/clave del `.env.local`)
mientras dure la sesión SSH.

## 8. Backups (obligatorio antes de meter clientes)

Decisión documentada: `pg_dump` programado + copia a object storage externo
con restauración ensayada. Mínimo viable:

```bash
sudo mkdir -p /var/backups/hermes
sudo tee /usr/local/bin/hermes-backup.sh > /dev/null <<'EOF'
#!/bin/bash
set -eu
STAMP=$(date +%Y%m%d-%H%M%S)
docker exec postgres-db pg_dump -U corebridge corebridge | gzip > /var/backups/hermes/corebridge-$STAMP.sql.gz
ls -t /var/backups/hermes/corebridge-*.sql.gz | tail -n +15 | xargs -r rm
EOF
sudo chmod +x /usr/local/bin/hermes-backup.sh
```

> Nota: el container se llama como lo nombre compose; si el nombre difiere,
> ajústalo según `docker ps`. Después: programar en cron (`0 3 * * *`) y
> configurar rclone hacia Backblaze B2/S3 — pendiente de que tengas la cuenta
> de object storage. **La restauración se ensaya una vez, en cuanto exista la
> primera copia.**

## 9. Problemas comunes

| Síntoma | Causa probable | Acción |
|---|---|---|
| `core-seed` falla | key de menos de 32 caracteres en `.env.local` | revisar logs del seed y regenerar la key |
| Bot de Telegram mudo | token incorrecto o tu ID no está en `TELEGRAM_ALLOWED_USERS` | verificar con @userinfobot tu ID y corregir `.env.local`, reiniciar el servicio |
| Build muere en el VPS | RAM insuficiente para compilar .NET | VPS chico: agregar swap o construir con menos paralelismo |
| `curl localhost:5080/health` no responde | core-api aún migra la BD | esperar 30 s y ver `logs core-api` |
| Puerto "inaccesible" desde internet | **es lo correcto** — nada se expone; se accede por túnel SSH | — |

## 10. Qué NO está en esta etapa (a propósito)

- Agentes de cliente (rockers, comitiva, demo) — perfiles `client*`, se levantan
  cuando el piloto lo requiera.
- WhatsApp Cloud API y túneles Cloudflare — esperan el alta de Meta.
- Toda exposición pública de puertos — no se necesita ninguna para el plano dueño.
