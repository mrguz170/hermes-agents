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
| Los archivos `infra/.env.local` e `infra/gcal.json` de tu máquina local | Ya existen, tienen secretos reales. **Nunca** se suben a git |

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

## 4. Copiar los secretos (`.env.local` y `gcal.json`)

En tu máquina Windows (PowerShell), desde la carpeta del repo local:

```powershell
scp infra\.env.local hermes@IP_DEL_VPS:~/hermes-agents/infra/.env.local
scp infra\gcal.json hermes@IP_DEL_VPS:~/hermes-agents/infra/gcal.json
```

En el VPS, protégelos:

```bash
chmod 600 ~/hermes-agents/infra/.env.local ~/hermes-agents/infra/gcal.json
```

**Verificación:**

```bash
ls -ld ~/hermes-agents/infra/.env.local ~/hermes-agents/infra/gcal.json
wc -l ~/hermes-agents/infra/.env.local
```

- Ambas rutas deben aparecer como **archivos** (`-rw-------`), no como directorios
  (`d...`). Si `gcal.json` falta antes del primer `docker compose up`, Docker puede
  crear un directorio vacío fantasma con ese nombre y el mount romperá `core-api`.
- `.env.local` debe tener contenido (`wc -l` > 10 líneas). No imprimas ni pegues el
  contenido de estos archivos en chats/logs.
- Para el importador real de consumo M5 debe existir `OPENROUTER_MANAGEMENT_KEY`
  con valor. Es una management key separada: la `OPENROUTER_API_KEY` usada por los
  agentes para llamar modelos no habilita `/api/v1/activity`. Verifica presencia sin
  exponer el secreto:

  ```bash
  grep -q '^OPENROUTER_MANAGEMENT_KEY=.\+' ~/hermes-agents/infra/.env.local \
    && echo "OPENROUTER_MANAGEMENT_KEY presente" \
    || echo "FALTA OPENROUTER_MANAGEMENT_KEY"
  ```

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

## 6. Actualizar una instalación existente

Usa esta sección cuando `main` ya tenga un fix o mejora y el VPS esté corriendo. No
la uses para la instalación inicial.

```bash
cd ~/hermes-agents || exit 1

# No pisar cambios locales del VPS
test -z "$(git status --porcelain)" || {
  echo "ERROR: el repo del VPS tiene cambios locales; no continúo."
  git status --short
  exit 1
}

git fetch origin
git pull --ff-only origin main
git log -1 --oneline   # confirma que es el commit esperado

# gcal.json debe ser archivo antes de cualquier recreate
test -f infra/gcal.json || {
  echo "ERROR: infra/gcal.json no existe o no es archivo."
  ls -ld infra/gcal.json 2>/dev/null
  exit 1
}

cd infra

# Recrear también core-seed: aplica migraciones nuevas y es idempotente.
# Sin esto, una migración puede quedar sin aplicar si el contenedor one-shot ya
# había terminado exitosamente en un arranque anterior.
docker compose -f docker-compose.phase1.yml --env-file .env.local up -d --build --force-recreate core-seed core-api
docker compose -f docker-compose.phase1.yml --env-file .env.local logs core-seed --tail 20

# Esperar salud real antes de tocar agentes; depends_on sólo espera arranque
for i in $(seq 1 20); do
  if curl -fsS localhost:5080/health >/dev/null && curl -fsS localhost:5080/ready >/dev/null; then
    break
  fi
  sleep 3
done
curl -fsS localhost:5080/health && echo
curl -fsS localhost:5080/ready && echo
```

Después elige el caso correcto:

1. **Si cambió `hermes-template`, `hermes-client-template` o un Dockerfile de agente**
   (config, SOUL, bootstrap): hay que reconstruir y recrear el agente afectado; un
   `restart` no actualiza la imagen ni el template copiado por bootstrap. Ejemplo
   para Eve:

   ```bash
   docker compose -f docker-compose.phase1.yml --env-file .env.local up -d --build --force-recreate hermes-owner
   ```

2. **Si sólo cambió core-api**: reinicia los agentes Hermes que estén corriendo para
   limpiar tools/schemas MCP cacheados, después de que `/health` y `/ready` ya
   respondieron:

   ```bash
   for service in $(docker compose -f docker-compose.phase1.yml --env-file .env.local ps --services --filter status=running | grep '^hermes-'); do
     echo "Reiniciando $service"
     docker compose -f docker-compose.phase1.yml --env-file .env.local restart "$service"
   done
   ```

Verificación final:

```bash
docker compose -f docker-compose.phase1.yml --env-file .env.local ps

# Si OPENROUTER_MANAGEMENT_KEY está configurada, el importador M5 debe importar
# o dejar evidencia de reintento; si falta, debe decir explícitamente que está idle.
docker compose -f docker-compose.phase1.yml --env-file .env.local logs core-api --tail 80 | grep -i "OpenRouter usage import"
```

### Si Eve no ve una tool MCP después del deploy

Distingue carga de visibilidad:

- Si la tool es nueva, revisa primero `mcp_servers.core.tools.include` en el
  template del agente: esa lista es whitelist exacta y la tool no se registra hasta
  ampliarla/quitarla. Luego hay que reconstruir y recrear el agente, no sólo editar
  el dashboard.
- Si la tool ya está registrada pero Eve no la ve como acción directa, Hermes la
  está difiriendo tras Tool Search/progressive disclosure. Para catálogos pequeños
  puede evaluarse esta configuración durable en el template:

  ```yaml
  tools:
    tool_search:
      enabled: off
  ```

- `/reload-mcp` existe en Telegram y refresca schemas a mitad de sesión, pero
  invalida prompt cache. En despliegues, el restart/recreate documentado arriba es
  la vía reproducible.

## 7. Ensayo end-to-end del plano dueño (la prueba que importa)

1. En Telegram, escríbele a tu bot del dueño: **"¿cuál es el consumo del mes?"**
2. El agente debe responder usando `get_usage` (aunque salga vacío/cero, lo
   importante es que piensa, llama al Core y contesta).
3. Si no responde en 1 minuto: revisar `TELEGRAM_BOT_TOKEN` y que tu ID de
   Telegram esté en `TELEGRAM_ALLOWED_USERS` del `.env.local` — es la causa #1
   de silencio del bot.

## 8. Acceso a paneles (opcional, por túnel SSH)

### 8.1 Dashboard del agente

El dashboard quedó en `127.0.0.1:9119` del VPS — inaccesible desde internet por
diseño. Para verlo, desde tu Windows:

```powershell
ssh -L 9119:localhost:9119 hermes@IP_DEL_VPS
```

y abre `http://localhost:9119` en el navegador (usuario/clave del `.env.local`)
mientras dure la sesión SSH.

### 8.2 Panel owner RBAC

El panel de roles/permisos quedó en `127.0.0.1:5080/owner/` del VPS. Mismo
patrón de túnel:

```powershell
ssh -L 5080:localhost:5080 hermes@IP_DEL_VPS
```

y abre `http://localhost:5080/owner/` en el navegador. Acceso:

1. Pega tu `CORE_API_KEY` del `.env.local` en el login — se usa una sola vez
   para crear la sesión y no se guarda en el navegador.
2. La sesión dura `OWNER_PANEL_SESSION_MINUTES` (480 = 8 h por defecto) y vive
   en una cookie `HttpOnly` + `SameSite=Strict`. Cierra con el botón **Salir**
   para revocarla; cada sesión queda registrada en
   `platform.info_owner_panel_sessions` (sólo hashes, nunca la key).
3. Desde el panel puedes: ver la matriz rol↔permiso, crear roles custom,
   activar/desactivar roles, otorgar/revocar permisos y reasignar el rol de una
   API key. Toda mutación pide motivo y audita en `platform.info_rbac_changes`.
4. Guardrail: el Core rechaza cualquier cambio que dejara al sistema sin una
   key owner con `platform.rbac.manage` (no te puedes auto-bloquear), y el
   panel no permite cambiar la audiencia operativa de una key ni crear/revocar
   keys.

## 9. Backups (obligatorio antes de meter clientes)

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

## 10. Problemas comunes

| Síntoma | Causa probable | Acción |
|---|---|---|
| `core-seed` falla | key de menos de 32 caracteres en `.env.local` | revisar logs del seed y regenerar la key |
| Bot de Telegram mudo | token incorrecto o tu ID no está en `TELEGRAM_ALLOWED_USERS` | verificar con @userinfobot tu ID y corregir `.env.local`, reiniciar el servicio |
| Build muere en el VPS | RAM insuficiente para compilar .NET | VPS chico: agregar swap o construir con menos paralelismo |
| `curl localhost:5080/health` no responde | core-api aún migra la BD | esperar 30 s y ver `logs core-api` |
| Calendar falla o el mount de `gcal.json` luce raro | `infra/gcal.json` faltaba y Docker creó un directorio fantasma | borrar ese directorio vacío, copiar el archivo por `scp`, recrear `core-api` |
| Eve no ve una tool nueva tras deploy | whitelist `tools.include` o Tool Search/progressive disclosure | revisar la subsección “Si Eve no ve una tool MCP después del deploy” en la sección 6 |
| Log `OpenRouter activity endpoint returned 403` | se usó la key normal de inferencia o falta crear la management key | crear la management key en OpenRouter y guardarla como `OPENROUTER_MANAGEMENT_KEY`, luego recrear `core-api` |
| Puerto "inaccesible" desde internet | **es lo correcto** — nada se expone; se accede por túnel SSH | — |

## 11. Qué NO está en esta etapa (a propósito)

- Agentes de cliente (rockers, comitiva, demo) — perfiles `client*`, se levantan
  cuando el piloto lo requiera.
- WhatsApp Cloud API y túneles Cloudflare — esperan el alta de Meta.
- Toda exposición pública de puertos — no se necesita ninguna para el plano dueño.
