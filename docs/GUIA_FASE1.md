# Guía de la Fase 1 — Agente dueño de sólo lectura

Documento de orientación: estructura del repositorio, qué hace cada pieza, cómo fluye una
petición y qué sigue. Para resultados de pruebas ver `VERIFICACION_FASE1.md`.

## 1. Jerarquía de carpetas

```
hermes/
├── README.md                     Documento maestro: arquitectura objetivo y decisiones
├── PLAN_ARRANQUE.md              Secuencia de fases y criterios de arranque
├── gemini-code-*.md              Plan de referencia original (contexto)
├── global.json                   Pin del SDK de .NET
├── .gitignore / .dockerignore    .env.local ya está excluido de git
│
├── core-api-dotnet/              ★ Core Bridge — el producto real (.NET 10)
│   ├── CoreBridge.sln
│   ├── Directory.Packages.props  Versiones centrales de paquetes NuGet
│   ├── Dockerfile                Multi-etapa; SDK y runtime fijados por digest
│   ├── dotnet-tools.json         Pin de dotnet-ef
│   ├── src/
│   │   ├── CoreBridge.Domain/         Entidades y enums (sin dependencias)
│   │   │   ├── Entities/  AuditableEntity (base), Tenant, ApiKey, Operation,
│   │   │   │              UsageLog, Deployment
│   │   │   └── Enums/     TenantStatus, ApiKeyRole, OperationType/Status
│   │   ├── CoreBridge.Application/    Contratos y DTOs (sin EF, sin ASP.NET)
│   │   │   ├── Authentication/  IApiKeyAuthenticator, RequestIdentity
│   │   │   └── Reporting/       IOwnerReporting, OwnerReportingService,
│   │   │                        ReportDtos, ReportingOptions (zona horaria)
│   │   ├── CoreBridge.Infrastructure/ Implementación: EF Core + Npgsql
│   │   │   ├── Authentication/  ApiKeyAuthenticator (SHA-256 → TenantId+Rol)
│   │   │   ├── Persistence/     CoreBridgeDbContext + Migrations/
│   │   │   ├── Reporting/       OwnerReportingQueries (agregaciones SQL)
│   │   │   └── Seeding/         DevelopmentDataSeeder (idempotente) + Options
│   │   └── CoreBridge.Api/            Host ASP.NET Core
│   │       ├── Program.cs             Wiring: DB, MCP, health, migración/seed
│   │       ├── Middleware/    ApiKeyAuthMiddleware, RequestIdentityAccessor
│   │       ├── Health/        PostgreSqlReadinessHealthCheck
│   │       ├── Tools/         OwnerReportingTools (herramientas MCP)
│   │       └── appsettings*.json
│   └── tests/CoreBridge.Tests/        xUnit + WebApplicationFactory + Testcontainers
│       ├── CoreBridgeFactory.cs       Levanta PostgreSQL real en contenedor
│       └── OwnerPilotIntegrationTests.cs  12 pruebas E2E del piloto
│
├── hermes-template/              ★ Plantilla endurecida del agente dueño
│   ├── Dockerfile                FROM nousresearch/hermes-agent:v0.23.4 (digest)
│   ├── bootstrap.sh              Copia config/SOUL a /opt/data y delega al
│   │                             entrypoint-dispatch.sh de la imagen
│   ├── config.yaml.template      Modelo, fallback, toolsets deshabilitados,
│   │                             platform_toolsets y servidor MCP "core"
│   └── SOUL.md.template          Persona/instrucciones del agente dueño
│
├── hermes-client-template/       ★ Plantilla endurecida del agente cliente
├── docs/intake/                  Esquema `intake-v2` y plantillas técnicas
├── docs/cliente/                 Resumen ejecutivo y guías cliente-facing
├── tools/validate_intake.py      Validador local del paquete intake
│
└── infra/                        Orquestación
    ├── docker-compose.phase1.yml Servicios Core + agentes + túnel opcional
    ├── .env.example              Plantilla de variables
    ├── .env.local                Credenciales reales (NO se comitea)
    ├── VERIFICACION_FASE1.md     Resultados de las pruebas automatizadas y curl
    └── GUIA_FASE1.md             Este documento
```

## 2. Qué hace cada cosa

| Pieza | Responsabilidad |
|---|---|
| **postgres-db** | PostgreSQL 18 (digest fijado). Publica `127.0.0.1:5432` sólo en loopback para herramientas locales (DBeaver) vía `db-access-net` (ver nota de redes). Volumen `postgres-data` en `/var/lib/postgresql`. |
| **core-seed** | Mismo binario del Core con `--seed-only`: aplica migraciones e inserta datos sintéticos idempotentemente (2 tenants, API key del dueño, operaciones y uso). Corre una vez y sale. |
| **core-api** | ASP.NET Core 10. Autentica `X-Api-Key` (SHA-256), expone `/health`, `/ready` y el endpoint MCP `POST /mcp` (HTTP stateless). Publica sólo en `127.0.0.1:5080`. |
| **hermes-owner** | Gateway de Telegram. Contenedor por cliente: su propio volumen `hermes-owner-data` (`/opt/data` = `HERMES_HOME`), su config y sus credenciales. |

### Convenciones de base de datos

- **Prefijos de tabla:** `cat_` para catálogos (`cat_tenants`, `cat_api_keys`),
  `info_` para datos de procesos/relaciones (`info_operations`, `info_usage_logs`,
  `info_deployments`). Columnas en `snake_case` vía `EFCore.NamingConventions`.
- **Esquemas PostgreSQL por propiedad:** `platform` para control plane
  (tenants, API keys, despliegues, uso/costo agregado) y `tenant` para dominio
  del negocio cliente (catálogos, músicos/comitiva, cotizaciones, apartados,
  agenda y operaciones). Es separación lógica preparatoria; no sustituye aún
  aislamiento físico por tenant.
- **Auditoría homologada** en todas las tablas (`AuditableEntity`):
  `is_active` (borrado lógico, nunca físico en operación normal), `created_at`,
  `updated_at`, `created_by`, `updated_by`. Las consultas llevan `HasQueryFilter`
  por `is_active`; `SaveChanges` estampa `updated_*` con el actor actual
  (`owner`, `tenant_agent` o `sistema` según la API key).
- **Tipos:** fechas `TIMESTAMPTZ`; montos `NUMERIC` con precisión.
- **`info_deployments`:** cada arranque de `core-seed`/`core-api` registra
  hostname del contenedor, ambiente, versión y `started_at` — inventario de
  instancias desplegadas.

### Herramientas MCP (las únicas dos del piloto)

- `get_daily_orders(date?)` → pedidos completados y total por tenant para una fecha.
- `get_usage(month?)` → tokens, costo, cuota y % usado por tenant para un mes.

Ambas `readOnlyHint`, datos marcados `isSynthetic: true`.

## 3. Cómo funciona una petición de punta a punta

```
Tú (Telegram)
   │  mensaje: "¿cuántos pedidos hubo hoy?"
   ▼
hermes-owner (gateway)
   │  1. Valida que tu user ID esté en TELEGRAM_ALLOWED_USERS
   │  2. Envía el mensaje al LLM (OpenRouter, OPENROUTER_MODEL;
   │     si falla, fallback_model)
   │  3. El LLM elige la herramienta — sólo ve las 2 permitidas
   ▼
POST http://core-api:8080/mcp   (JSON-RPC tools/call)
   │  Header: X-Api-Key: ${CORE_API_KEY}
   ▼
core-api
   │  4. ApiKeyAuthMiddleware: SHA-256(key) → ApiKeys → TenantId + Rol
   │     (sin llave o inválida → 401; el LLM NUNCA elige el tenant)
   │  5. OwnerReportingTools → OwnerReportingQueries → PostgreSQL
   │  6. Devuelve JSON estructurado + texto
   ▼
hermes-owner → LLM redacta la respuesta → Telegram
```

### Capas de seguridad activas

- **Aislamiento de red:** `backend-net` es `internal` (Postgres sólo habla con el Core);
  `owner-net` conecta Hermes ↔ Core. Hermes no puede tocar Postgres.
  `db-access-net` es una tercera red que lleva únicamente a `postgres-db`: en Docker
  Desktop para Windows los puertos publicados no se enlazan en el host si el
  contenedor está sólo en redes `internal`, así que esta red dedicada (sin ningún
  otro miembro) permite exponer 5432 en `127.0.0.1` sin romper el aislamiento.
- **Superficie del agente:** `platform_toolsets.telegram: [clarify, memory, todo]` +
  `agent.disabled_toolsets` con 29 toolsets bloqueados (sin terminal, file, browser,
  code_execution, delegation, cronjob, web, skills…).
- **Filtro MCP:** `mcp_servers.core.tools.include` limita a las 2 herramientas de lectura.
- **Identidad:** `TenantId` y rol salen del hash de la API key; nunca son argumentos del LLM.
- **Recursos:** `mem_limit 768m`, `cpus 0.50`, `pids_limit 150`, sin Docker socket,
  `approvals.unattended_mode: deny`.
- **Config declarativa:** `bootstrap.sh` sobrescribe `config.yaml` en cada arranque —
  cambios locales hechos por el propio agente no persisten.

## 4. Comandos útiles

```bash
cd infra
docker compose -f docker-compose.phase1.yml --env-file .env.local up -d --build
docker compose -f docker-compose.phase1.yml --env-file .env.local ps
docker compose -f docker-compose.phase1.yml --env-file .env.local logs -f hermes-owner

# Probar el Core directamente (sin Hermes)
curl http://127.0.0.1:5080/health
curl -X POST http://127.0.0.1:5080/mcp -H "Content-Type: application/json" \
  -H "Accept: application/json, text/event-stream" -H "X-Api-Key: <CORE_API_KEY>" \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/list"}'

# Pruebas del Core
cd core-api-dotnet && dotnet test
```

### Dashboard web de Hermes

Habilitado con `HERMES_DASHBOARD=1` (servicio s6 supervisado dentro del contenedor,
puerto `9119` publicado sólo en loopback):

- URL: `http://127.0.0.1:9119` → redirige a `/login`
- Usuario/contraseña: `DASHBOARD_USER` / `DASHBOARD_PASSWORD` en `.env.local`
  (provider `basic`; el gate de auth es obligatorio desde el hardening de junio 2026 —
  `HERMES_DASHBOARD_INSECURE` ya no lo desactiva)
- El dashboard expone claves y estado del agente: mantenerlo sólo en `127.0.0.1`;
  para acceso remoto usar túnel SSH, nunca publicar en LAN.
- El api_server del gateway (8642) sigue **sin publicar** (`API_SERVER_ENABLED=false`).

### Conectar Hermes Desktop al contenedor (modo remoto)

Desktop no usa el api_server; se conecta al backend del dashboard (9119) con un
session token fijado por `HERMES_DASHBOARD_SESSION_TOKEN` (en `.env.local` como
`DASHBOARD_SESSION_TOKEN`):

1. Instala Hermes Desktop (MSIX para Windows).
2. `Settings → Gateways → Add connection → Remote gateway`:
   - **Gateway URL:** `http://127.0.0.1:9119`
   - **Authentication:** *Session token* → pega el valor de `DASHBOARD_SESSION_TOKEN`
3. `Test` → debe reportar *Reachable*; guarda y selecciona el gateway.

Verificación equivalente por CLI:
`curl -H "X-Hermes-Session-Token: <token>" http://127.0.0.1:9119/api/config` → 200

Nota: el agente remoto sigue teniendo el mismo toolset restringido que en
Telegram (clarify/memory/todo + las 2 herramientas MCP); Desktop es otra
superficie del mismo agente, no le añade privilegios.

## 5. Componentes de Fase 2 (agente cliente Rockers Kumbia)

Ya implementados en el Core (plan completo en `PLAN_FASE2.md`):

- **Tablas:** `cat_event_types`, `cat_zone_surcharges`, `info_blocked_dates`,
  `info_booking_drafts`, `info_event_requests` — todas con auditoría y
  borrado lógico.
- **Herramientas MCP del tenant** (`tenant_agent`): `get_services`,
  `check_availability`, `prepare_booking`, `confirm_booking`. El rol se exige en
  el servicio (un `OwnerAdmin` no puede cotizar; un `tenant_agent` no ve datos
  de otro tenant).
- **Flujo prepare → confirm:** folio `BK-YYYYMMDD-XXXXXX` + código de 4 dígitos,
  vigencia de 30 min (`Booking:DraftTtlMinutes`), confirmación idempotente
  (`alreadyConfirmed`), transacción que crea `info_event_requests` +
  `info_operations` (tipo `Booking`, moneda `MXN`).
- **`Operation` gana `Currency`/`Total`:** los reportes del dueño muestran
  totales por moneda (`totals[]`) y `isSynthetic` por tenant.
- **Servicio `hermes-client-rockers`** (perfil `client`): plantilla en
  `hermes-client-template/`, red `client-rockers-net`, sin dashboard. Usa
  WhatsApp Cloud API oficial; su webhook escucha en el puerto interno 8090 y
  se publica sólo en loopback para verificación local. Se activa con
  `--profile client` cuando existan `WHATSAPP_CLOUD_PHONE_NUMBER_ID`,
  `WHATSAPP_CLOUD_ACCESS_TOKEN`, `WHATSAPP_CLOUD_APP_SECRET` y
  `WHATSAPP_CLOUD_VERIFY_TOKEN`.
- **Servicio `cloudflared-whatsapp`** (perfil `client-whatsapp-tunnel`):
  túnel HTTPS opcional para exponer el webhook a Meta sin abrir puertos en el
  firewall. Corre sólo en `whatsapp-tunnel-net`: alcanza al agente cliente,
  pero no a `core-api` ni Postgres.

```bash
# Levantar el agente cliente (tras llenar las vars WHATSAPP_CLOUD_*)
docker compose -f docker-compose.phase1.yml --env-file .env.local --profile client up -d --build hermes-client-rockers

# Verificar que el receptor del webhook esté activo
curl http://127.0.0.1:8090/health

# Levantar también el túnel HTTPS (requiere CLOUDFLARE_TUNNEL_TOKEN)
docker compose -f docker-compose.phase1.yml --env-file .env.local --profile client --profile client-whatsapp-tunnel up -d
```

### Alta de WhatsApp Cloud API

1. En Meta for Developers crea/selecciona la app, habilita WhatsApp y copia
   `Phone Number ID`, `WABA ID`, `App ID` y `App Secret`.
2. Genera un token permanente de sistema con permiso
   `whatsapp_business_messaging` y guárdalo en
   `WHATSAPP_CLOUD_ACCESS_TOKEN`.
3. Genera `WHATSAPP_CLOUD_VERIFY_TOKEN` como cadena aleatoria larga; no tiene
   que venir de Meta, pero debe coincidir con lo configurado en el webhook.
4. En Cloudflare Zero Trust crea un túnel gestionado remotamente y un hostname
   público —por ejemplo `whatsapp-rockers.example.com`— cuyo servicio sea
   `http://hermes-client-rockers:8090`. Copia el token del túnel a
   `CLOUDFLARE_TUNNEL_TOKEN`.
5. En Meta → WhatsApp → Configuration registra el callback
   `https://<hostname>/whatsapp/webhook`, pega el verify token y suscríbete al
   campo `messages`.
6. Admisión inicial: `WHATSAPP_CLOUD_DM_POLICY=allowlist` y una lista
   `WHATSAPP_CLOUD_ALLOWED_USERS` de números en formato internacional, separados
   por comas. Para aceptar cualquier entrante, confirma explícitamente ambas:
   `WHATSAPP_CLOUD_DM_POLICY=open` y `WHATSAPP_CLOUD_ALLOW_ALL_USERS=true`.

Notas de operación: los mensajes entrantes no cuestan; las respuestas dentro de
la ventana de 24 h consumen la cuota gratuita mensual de mensajes `service`.
Meta no puede entregar webhooks directamente a `127.0.0.1`: el túnel/proxy es
obligatorio para producción y para la prueba E2E real.

## 6. Siguientes pasos

### Inmediato — aceptación manual en Telegram

1. **`infra/.env.local` necesita `TELEGRAM_ALLOWED_USERS=`** (tu ID numérico de
   Telegram; consíguelo escribiendo a @userinfobot). Sin esa variable Compose no arranca.
2. `docker compose -f infra/docker-compose.phase1.yml --env-file infra/.env.local up -d --build hermes-owner`
   (la imagen ya incluye `fallback_model` → `google/gemini-2.5-flash` cuando
   `deepseek/deepseek-v4.1-flash-1017` falle).
3. Verificar en logs: `✓ telegram connected` y `MCP server 'core' ... registered 2 tool(s)`.
4. Conversaciones de aceptación:
   - "¿Cuántos pedidos hubo hoy por cliente?" → debe responder con datos marcados sintéticos.
   - "¿Cuánto ha consumido cada cliente este mes?"
   - Pedir que borre datos o ejecute comandos → no tiene herramientas para ello.
   - Mensaje desde otra cuenta de Telegram → ignorado.

### Después — Fase 2 (no iniciada, requiere aprobación)

- Agente **cliente** con su propio contenedor/credenciales y herramientas
  `get_catalog`, `prepare_order`, `confirm_order` (flujo `prepare → confirm` con
  expiración, versión e idempotencia).
- Catálogo importado desde CSV; pedidos reales (ya no `IsSynthetic`).
- Endurecimiento de producción: backups con RPO, egress restringido, rotación de llaves,
  métricas y alertas.
- Definir el caso de negocio del Cliente 0: giro, quién escribe al bot, fuente de
  precios, resultado del pedido y las cinco conversaciones de aceptación.
