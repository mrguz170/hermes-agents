# Hermes Agents + Core Bridge

Plataforma multi-tenant para operar agentes conversacionales de negocio desde una
sola base de control.

La idea central es separar dos responsabilidades:

- **Hermes Agent** conversa con usuarios por canales como Telegram o WhatsApp.
- **Core Bridge (.NET + PostgreSQL)** es la autoridad de negocio: identidad,
  permisos, tenants, catálogos, cotizaciones, disponibilidad, calendario, cuotas,
  reportes y auditoría.

Los agentes no ejecutan shell, no leen archivos del servidor, no navegan web y no
tienen acceso directo a PostgreSQL. Sólo llaman herramientas MCP expuestas por el
Core con una API key propia.

---

## 1. Estado actual del proyecto

Componentes principales implementados:

- Servidor **MCP sobre HTTP** en `POST /mcp`.
- API key por agente, con autenticación server-side.
- RBAC configurable: audiencias operativas, roles y permisos, con panel owner
  mínimo en `http://127.0.0.1:5080/owner/` (matriz, roles custom, asignación de
  roles a API keys; sesiones con cookie `HttpOnly` + CSRF).
- Tenant plataforma (`Hermes Core`) y aislamiento por `tenant_id`.
- Flujo de booking por tenant con aprobación humana:
  - solicitud;
  - revisión de comitiva;
  - cotización aprobada/rechazada;
  - aceptación del cliente con folio + código;
  - confirmación/rechazo final;
  - creación del evento en Google Calendar.
- Agenda del dueño en Google Calendar.
- Reportes owner de operaciones y consumo.
- Monitoreo owner read-only: funnel de bookings, trazabilidad por folio e
  inventario de tenants.
- Importador manual de intake desde CSV exportados de un Google Sheet maestro.
- Despliegue Docker Compose owner-only y perfiles opcionales para un tenant
  público/comitiva.

El despliegue soportado actualmente puede ser **owner-only**:

```text
postgres-db + core-seed + core-api + hermes-owner
```

Los servicios de tenant son perfiles opcionales y no deben levantarse hasta que
exista un cliente real configurado.

---

## 2. Arquitectura general

```text
                 Usuarios finales / dueño / comitiva
                              │
                 Telegram o WhatsApp Cloud API
                              │
        ┌─────────────────────┼─────────────────────────┐
        │                     │                         │
┌───────▼────────┐   ┌────────▼─────────┐      ┌────────▼─────────┐
│ hermes-owner   │   │ hermes-client-*  │      │ hermes-client-*  │
│ Eve            │   │ agente público   │      │ comitiva         │
│ owner/admin    │   │ tenant agent     │      │ tenant admin     │
└───────┬────────┘   └────────┬─────────┘      └────────┬─────────┘
        │                     │                         │
        └────────────── MCP HTTP POST /mcp ─────────────┘
                              │ X-Api-Key
                    ┌─────────▼─────────┐
                    │ Core Bridge .NET  │
                    │ - autenticación   │
                    │ - RBAC/permisos   │
                    │ - dominio booking │
                    │ - reportes        │
                    │ - Google Calendar │
                    │ - PDF cotización  │
                    └─────────┬─────────┘
                              │ EF Core / Npgsql
                    ┌─────────▼─────────┐
                    │ PostgreSQL        │
                    │ platform + tenant │
                    └───────────────────┘
```

### Invariantes importantes

- El LLM nunca recibe `tenant_id` como argumento para operar otro tenant.
- `tenant_id` se deriva en el servidor desde la API key autenticada.
- Las tools owner pueden recibir `tenantCode`, pero el servidor lo resuelve a
  `tenant_id`; el código no sustituye autenticación.
- Los agentes sólo ven las tools incluidas en su `config.yaml`.
- Los montos, disponibilidad, permisos, vigencias y estados se calculan en C#.
- Las cotizaciones no se muestran al cliente final antes de aprobación humana.
- PostgreSQL no se expone públicamente; en compose queda ligado a `127.0.0.1`.

---

## 3. Organización del repositorio

```text
hermes/
├── core-api-dotnet/          # Solución .NET del Core Bridge
│   ├── src/
│   │   ├── CoreBridge.Api/
│   │   ├── CoreBridge.Application/
│   │   ├── CoreBridge.Domain/
│   │   └── CoreBridge.Infrastructure/
│   ├── tests/
│   ├── Dockerfile
│   ├── Directory.Packages.props
│   └── AGENTS.md             # Reglas obligatorias del Core
│
├── hermes-template/          # Plantilla del agente owner ("Eve")
│   ├── Dockerfile
│   ├── bootstrap.sh
│   ├── config.yaml.template
│   └── SOUL.md.template
│
├── hermes-client-template/   # Plantilla reusable de agente tenant
│   ├── Dockerfile
│   ├── bootstrap.sh
│   ├── config.yaml.template          # agente público
│   ├── config-comitiva.yaml.template # comitiva/aprobaciones
│   ├── SOUL.md.template              # agente público
│   └── SOUL_COMITIVA.md.template     # comitiva
│
├── infra/
│   ├── docker-compose.phase1.yml
│   ├── .env.example
│   ├── branding/
│   └── intake/               # CSV temporales de importación, gitignored/local
│
├── docs/                     # Arquitectura, runbooks, roadmap e intake
│   ├── AGENTS.md             # Convenciones de BD/contratos
│   ├── ARQUITECTURA_SISTEMA.md
│   ├── RUNBOOK_DESPLIEGUE_VPS.md
│   ├── MEJORAS.md
│   ├── cliente/
│   └── intake/
│
├── tools/                    # Utilidades Python del intake
│   ├── build_intake_xlsx.py
│   └── validate_intake.py
│
└── scripts/                  # Scripts auxiliares/históricos
```

Archivos locales que **no** deben versionarse:

```text
infra/.env.local
infra/gcal.json
infra/intake/*.csv
```

---

## 4. Core Bridge .NET

La solución `core-api-dotnet` usa **.NET 10** y está separada en capas.

### 4.1 `CoreBridge.Domain`

Contiene el modelo de dominio:

- `Tenant`, `ApiKey`, `Role`, `Permission`, `RolePermission`, `RbacChange`.
- `EventType`, `ZoneSurcharge`, `Musician`.
- `BookingDraft`, `EventRequest`, `BlockedDate`, `Operation`.
- `UsageLog`, `Deployment`.
- Enums de roles, audiencias, estados de booking, solicitudes y permisos.
- `AuditableEntity`, con `is_active`, `created_at`, `updated_at`,
  `created_by`, `updated_by`.

No depende de ASP.NET ni de EF Core.

### 4.2 `CoreBridge.Application`

Contiene puertos, DTOs y casos de uso.

Carpetas principales:

- `Authentication/`
  - `IApiKeyAuthenticator`
  - `IPermissionAuthorizer`
  - `RequestIdentity`
- `Auditing/`
  - `IAuditActor`
- `Booking/`
  - catálogo, disponibilidad, solicitudes, aprobaciones, aceptación,
    confirmación Calendar y PDF.
- `Calendar/`
  - agenda del dueño/tenant autenticado.
- `Operations/`
  - contratos owner read-only para funnel, trazabilidad e inventario.
- `Rbac/`
  - administración backend de roles, permisos y asignación a API keys.
- `Reporting/`
  - reportes owner y contratos de importación de uso OpenRouter.

Aquí se decide **qué puede hacer** cada actor; no se implementan detalles de
PostgreSQL o Google.

### 4.3 `CoreBridge.Infrastructure`

Implementa los puertos e integraciones.

Carpetas principales:

- `Authentication/`
  - hash/validación de API keys;
  - `PermissionAuthorizer` con default-deny y caché de permisos.
- `Booking/`
  - `BookingStore` sobre EF Core;
  - `GoogleCalendarEventWriter`;
  - `QuestPdfQuoteRenderer`.
- `Intake/`
  - lectura/validación/importación de CSV del Google Sheet maestro.
- `Operations/`
  - agregación de funnel, trazabilidad e inventario sin PII innecesaria.
- `Persistence/`
  - `CoreBridgeDbContext`;
  - mapeo de esquemas `platform` y `tenant`;
  - migraciones EF Core.
- `Rbac/`
  - servicio administrativo para matriz de permisos, roles custom,
    grants/revokes y asignación de roles a API keys.
- `Reporting/`
  - consultas owner;
  - importador de actividad OpenRouter.
- `Seeding/`
  - seed idempotente de desarrollo/despliegue controlado.

### 4.4 `CoreBridge.Api`

Host ASP.NET Core.

Responsabilidades:

- registrar servicios y DbContext en `Program.cs`;
- exponer MCP en `POST /mcp`;
- aplicar middleware de autenticación `X-Api-Key`;
- exponer `/health` y `/ready`;
- exponer REST auxiliar `GET /quotes/{folio}/pdf`;
- ejecutar comandos CLI:
  - `--seed-only`
  - `--import-intake`

Las tools MCP están en `src/CoreBridge.Api/Tools`:

| Archivo | Audiencia | Herramientas |
|---|---|---|
| `ClientBookingTools.cs` | tenant público | `get_services`, `get_musicians`, `check_availability`, `submit_booking_request`, `accept_approved_quote`, `get_booking_status` |
| `TenantAdminTools.cs` | comitiva | `get_pending_quote_requests`, `approve_quote_request`, `reject_quote_request`, `get_pending_calendar_confirmations`, `confirm_calendar_event`, `reject_calendar_event`, `get_booking_status` |
| `OwnerReportingTools.cs` | owner | `get_daily_orders`, `get_usage` |
| `OwnerOperationsTools.cs` | owner | `get_booking_funnel`, `find_booking`, `get_tenant_inventory` |
| `CalendarAgendaTools.cs` | owner/tenant autenticado | `list_calendar_events`, `create_calendar_event`, `update_calendar_event`, `delete_calendar_event` |

---

## 5. Cómo funciona la autenticación y RBAC

Cada agente envía:

```http
POST /mcp
X-Api-Key: <api-key-del-agente>
```

El flujo server-side es:

```text
X-Api-Key
   ↓
hash SHA-256
   ↓
platform.cat_api_keys
   ↓
tenant_id + audience + role_id + revoked_at/expires_at
   ↓
PermissionAuthorizer
   ↓
permiso requerido por la tool
   ↓
servicio de aplicación
```

Hay dos conceptos separados:

- **`Audience`**: control operativo de la key.
  - `Platform`: control plane.
  - `TenantPublic`: agente público de un tenant.
  - `TenantInternal`: comitiva/administración interna.
- **`RoleId`**: rol configurable con permisos granteados.

Esto permite cambiar permisos sin confundir una key pública de tenant con una
key interna o una key de plataforma.

Los permisos se almacenan en:

```text
platform.cat_roles
platform.cat_permissions
platform.cat_role_permissions
platform.info_rbac_changes
```

Las asignaciones a keys viven en `platform.cat_api_keys.role_id`.

### Panel owner RBAC

El Core sirve un panel mínimo en `GET /owner/` (página estática pública; todos
los datos requieren sesión):

- `POST /owner/session` crea la sesión con la API key owner (cookie
  `HttpOnly`, `SameSite=Strict`; la key nunca se guarda en el navegador).
- `/owner/api/*` requiere la cookie de sesión; las mutaciones además exigen el
  header `X-CSRF-Token`.
- Las sesiones viven en `platform.info_owner_panel_sessions` (hashes,
  expiración, `revoked_at`); la API key se revalida en cada request.
- El login está limitado por IP (`OwnerPanel:LoginPermitLimit` por
  `OwnerPanel:LoginWindowMinutes`).
- Operaciones: ver la matriz rol↔permiso, crear roles custom, activar/
  desactivar roles, dar/quitar permisos y reasignar `RoleId` a keys — todo con
  `reason` obligatorio y auditoría en `platform.info_rbac_changes`.
- El panel **no** puede cambiar la `Audience` de una key ni crear/revocar keys.

---

## 6. PostgreSQL y lectura de datos por clientes

La base `corebridge` está dividida por propiedad lógica.

### Schema `platform`

Control plane de Hermes:

```text
platform.cat_tenants
platform.cat_api_keys
platform.cat_roles
platform.cat_permissions
platform.cat_role_permissions
platform.info_rbac_changes
platform.info_deployments
platform.info_usage_logs
```

### Schema `tenant`

Datos operativos por tenant:

```text
tenant.cat_event_types
tenant.cat_zone_surcharges
tenant.cat_musicians
tenant.info_blocked_dates      # legado; Calendar ya es fuente operativa
tenant.info_booking_drafts
tenant.info_event_requests
tenant.info_operations
```

### Camino real: BD → agente cliente

Ejemplo: el agente público pregunta por servicios.

```text
Usuario final: "¿qué servicios ofrecen?"
        ↓
Hermes client llama get_services por MCP
        ↓
Middleware autentica X-Api-Key
        ↓
Core resuelve tenant_id desde la key
        ↓
BookingService.GetServicesAsync()
        ↓
IBookingStore consulta tenant.cat_event_types
        WHERE tenant_id = <tenant autenticado>
        ↓
DTO estructurado sin tenantId interno
        ↓
Hermes redacta la respuesta en lenguaje natural
```

Ejemplo: solicitud de cotización.

```text
Usuario final da fecha, horario, zona, ubicación y contacto
        ↓
submit_booking_request
        ↓
Core consulta cat_event_types + cat_zone_surcharges
        ↓
Calcula total estimado en C#
        ↓
Crea tenant.info_booking_drafts con folio BK-YYYYMMDD-XXXXXX
        ↓
Devuelve folio/estado al agente
        ↓
El cliente no ve precio hasta aprobación humana
```

Ejemplo: aprobación de la comitiva.

```text
Comitiva llama approve_quote_request
        ↓
Core valida permiso interno del tenant
        ↓
Actualiza BookingDraft a QuoteApproved
        ↓
Hace visible el código de confirmación (creado en el submit) y fija la vigencia
        ↓
El PDF puede descargarse por /quotes/{folio}/pdf
```

### Fuente de verdad del catálogo

El **Google Sheet maestro** sigue siendo la fuente de captura/onboarding del
cliente. La BD es la fuente de ejecución una vez importado el paquete.

Flujo:

```text
Google Sheet maestro
        ↓ exportación temporal a CSV
tools/validate_intake.py
        ↓
infra/intake/*.csv
        ↓
core-intake-import --tenant-id <guid>
        ↓
tenant.cat_event_types / cat_zone_surcharges / cat_musicians / FAQ
        ↓
tools MCP del agente cliente
```

No se recomienda editar catálogo directo en BD mientras el Sheet siga siendo
fuente operativa.

### Disponibilidad y calendario

`check_availability` y `submit_booking_request` validan contra **Google
Calendar**, no contra `info_blocked_dates`.

La tabla `info_blocked_dates` queda sólo como legado. Un tenant sin
`calendar_id` configurado produce un error explícito de configuración.

---

## 7. Plantillas Hermes

Las plantillas construyen contenedores desde la imagen fijada de Hermes Agent.
Cada Dockerfile copia:

- `bootstrap.sh`;
- `config.yaml.template` renombrado como `config.yaml`;
- `SOUL.md.template` renombrado como `SOUL.md`.

Al arrancar, `bootstrap.sh` copia esos archivos a `/opt/data` y luego ejecuta el
entrypoint normal de Hermes Agent.

### 7.1 `config.yaml`

Es el contrato operativo del agente:

- proveedor/modelo OpenRouter;
- toolsets internos deshabilitados;
- plataforma habilitada (`telegram` o `whatsapp_cloud`);
- política de approvals;
- servidor MCP;
- header `X-Api-Key`;
- whitelist exacta de tools MCP.

Ejemplo de whitelist del owner:

```yaml
mcp_servers:
  core:
    url: "http://core-api:8080/mcp"
    headers:
      X-Api-Key: "${CORE_API_KEY}"
    tools:
      include:
        - get_daily_orders
        - get_usage
        - get_booking_funnel
        - find_booking
        - get_tenant_inventory
        - list_calendar_events
        - create_calendar_event
        - update_calendar_event
        - delete_calendar_event
```

Ejemplo de whitelist del agente público de tenant:

```yaml
tools:
  include:
    - get_services
    - get_musicians
    - check_availability
    - submit_booking_request
    - accept_approved_quote
    - get_booking_status
```

Ejemplo de comitiva:

```yaml
tools:
  include:
    - get_pending_quote_requests
    - approve_quote_request
    - reject_quote_request
    - get_pending_calendar_confirmations
    - confirm_calendar_event
    - reject_calendar_event
    - get_booking_status
```

### 7.2 `SOUL.md`

Define el comportamiento conversacional:

- identidad del agente;
- qué puede prometer;
- qué debe preguntar;
- qué información no puede inventar;
- cuándo confirmar una acción;
- qué datos no debe exponer.

`SOUL.md` no sustituye seguridad server-side. Es una guía de comportamiento;
los permisos reales están en el Core y en la whitelist MCP.

### 7.3 Owner: `hermes-template`

Agente privado del dueño, llamado **Eve**.

- Canal actual: Telegram.
- Dashboard local en `127.0.0.1:9119`.
- Key: `CORE_API_KEY`.
- Puede consultar reportes, funnel, inventario y trazabilidad.
- Puede gestionar la agenda del dueño.
- No puede pausar tenants, crear servicios, modificar catálogos ni administrar
  usuarios desde chat.

### 7.4 Tenant: `hermes-client-template`

Plantilla reusable para agentes de clientes.

Variantes:

- default: agente público por WhatsApp Cloud API;
- `CLIENT_SOUL_VARIANT=comitiva`: agente interno de aprobaciones por Telegram.

El bootstrap exige variables según la variante:

- público: credenciales WhatsApp + `CLIENT_CORE_API_KEY`;
- comitiva: Telegram + `CLIENT_CORE_API_KEY` administrativa.

La variante `demo` fue retirada y falla explícitamente si se intenta usar.

---

## 8. Flujo comercial de booking

```text
Cliente final
   │ pregunta servicios/disponibilidad
   ▼
get_services / get_musicians / check_availability
   │
   ▼ datos completos del evento
submit_booking_request
   │
   ▼ BookingDraft PendingOwnerReview
Comitiva revisa
   ├─ approve_quote_request ─► QuoteApproved + expone código + vigencia
   │                              │
   │                              ▼ PDF + datos al cliente
   │                         accept_approved_quote
   │                              │
   │                              ▼ ClientAccepted + EventRequest
   │                         confirm_calendar_event
   │                              │
   │                              ▼ CalendarConfirmed + evento Google
   │
   └─ reject_quote_request ─► QuoteRejected
```

Otro camino final:

```text
reject_calendar_event → CalendarRejected
```

Reglas:

- `submit_booking_request` no muestra precio al cliente final.
- `approve_quote_request` puede ajustar el monto.
- `accept_approved_quote` exige folio + código.
- `confirm_calendar_event` es idempotente y crea el evento sólo una vez.
- `reject_calendar_event` evita crear evento.

---

## 9. Despliegue con Docker Compose

Archivo principal:

```text
infra/docker-compose.phase1.yml
```

Servicios base:

| Servicio | Qué hace |
|---|---|
| `postgres-db` | PostgreSQL 18, volumen persistente, red interna |
| `core-seed` | corre migraciones y seed idempotente owner/platform |
| `core-api` | MCP, REST auxiliar, integraciones y reglas de negocio |
| `hermes-owner` | agente Eve por Telegram |

Servicio manual:

| Servicio | Uso |
|---|---|
| `core-intake-import` | importa CSV del Sheet maestro a un tenant existente |

Perfiles opcionales:

| Perfil | Servicio |
|---|---|
| `client` | `hermes-client-rockers` |
| `client-comitiva` | `hermes-client-rockers-comitiva` |
| `client-whatsapp-tunnel` | `cloudflared-whatsapp` |

### Owner-only mínimo

Desde `infra/`:

```bash
docker compose -f docker-compose.phase1.yml --env-file .env.local \
  up -d --build postgres-db core-seed core-api hermes-owner
```

Variables mínimas esperadas:

```env
POSTGRES_PASSWORD=<secreto>
CORE_API_KEY=<secreto-largo>
TELEGRAM_BOT_TOKEN=<token>
TELEGRAM_ALLOWED_USERS=<ids-autorizados>
OPENROUTER_API_KEY=<key>
OPENROUTER_MODEL=<modelo>
DASHBOARD_PASSWORD=<secreto>
DASHBOARD_SESSION_TOKEN=<secreto>
SEED_SAMPLE_DATA=false
SEED_CLIENT_CATALOG=false
CLIENT_CORE_API_KEY=
CLIENT_ADMIN_CORE_API_KEY=
INTAKE_TENANT_ID=
INTAKE_TENANT_NAME=
```

Para tenant real, definir las keys/cliente y usar los perfiles correspondientes.
No levantar perfiles cliente si aún no existe el tenant.

### Panel RBAC

Con `core-api` arriba, el panel owner está en `http://127.0.0.1:5080/owner/`.
En el VPS se accede por túnel SSH:

```bash
ssh -L 5080:127.0.0.1:5080 <vps>
# luego abrir http://127.0.0.1:5080/owner/ en el navegador local
```

### Verificación básica

```bash
docker compose -f docker-compose.phase1.yml --env-file .env.local ps
curl -fsS http://127.0.0.1:5080/health
curl -fsS http://127.0.0.1:5080/ready
docker compose -f docker-compose.phase1.yml --env-file .env.local logs --tail=100 core-seed
docker compose -f docker-compose.phase1.yml --env-file .env.local logs --tail=100 core-api
```

Runbook completo:

```text
docs/RUNBOOK_DESPLIEGUE_VPS.md
```

---

## 10. Desarrollo local del Core

Requisitos:

- .NET SDK 10;
- Docker para pruebas de integración/Testcontainers;
- PostgreSQL local o el contenedor del compose.

Comandos obligatorios antes de cerrar cambios:

```bash
cd core-api-dotnet
dotnet build
dotnet format --verify-no-changes
dotnet test
```

Convenciones obligatorias:

```text
core-api-dotnet/AGENTS.md
docs/AGENTS.md
```

Puntos críticos:

- toda entidad hereda `AuditableEntity`;
- borrado lógico con `is_active`, no `DELETE` físico en operación normal;
- schema `platform` para control plane;
- schema `tenant` para dominio de negocio;
- fechas `TIMESTAMPTZ`/`DateTimeOffset`;
- montos `NUMERIC`, nunca `float`/`double`;
- outputs MCP estables: colecciones no nulas, strings ausentes como
  `string.Empty`, booleanos `HasX` cuando aplique;
- toda tool nueva requiere pruebas de autorización, schema y caso vacío.

---

## 11. Qué puede hacer Eve hoy

Tools habilitadas al owner:

- `get_daily_orders`
- `get_usage`
- `get_booking_funnel`
- `find_booking`
- `get_tenant_inventory`
- `list_calendar_events`
- `create_calendar_event`
- `update_calendar_event`
- `delete_calendar_event`

Ejemplos en Telegram:

```text
Dame el inventario de tenants.
Muéstrame el funnel de bookings de los últimos 30 días.
Busca el booking con folio BK-20261220-A1B2C3.
¿Qué eventos tengo en los próximos 7 días?
Dame el consumo y costo de este mes.
```

Las herramientas owner son read-only para la operación de tenants. La única
capacidad de escritura actual de Eve es la agenda del dueño, con confirmación
previa según el SOUL.

---

## 12. Documentación útil para colaboradores

- `docs/ARQUITECTURA_SISTEMA.md` — arquitectura detallada del sistema.
- `docs/RUNBOOK_DESPLIEGUE_VPS.md` — despliegue y actualización en VPS.
- `docs/MEJORAS.md` — roadmap y notas de diseño.
- `docs/intake/00_LEEME.md` — flujo Sheet maestro → CSV → BD.
- `docs/cliente/` — material orientado al cliente.
- `core-api-dotnet/AGENTS.md` — reglas de entidades, BD y contratos MCP.
- `docs/AGENTS.md` — convenciones equivalentes para documentación/datos.

## 13. Reglas rápidas al contribuir

1. No introducir herramientas de ejecución en agentes: nada de terminal,
   browser, filesystem o ejecución de código.
2. No permitir que el LLM decida `tenant_id`, precios, permisos ni cuotas.
3. No exponer `tenantId`, API keys, contactos internos ni PII innecesaria en
   outputs MCP.
4. Toda mutación relevante debe ser autorizada, auditable e idempotente donde
   aplique.
5. Sheet maestro sigue siendo fuente de intake/catálogo; Calendar es fuente de
   disponibilidad.
6. Antes de agregar una tool nueva, definir:
   - permiso requerido;
   - audiencia/scope;
   - DTO de salida estable;
   - redacción de datos sensibles;
   - pruebas de autorización/schema/caso vacío.
