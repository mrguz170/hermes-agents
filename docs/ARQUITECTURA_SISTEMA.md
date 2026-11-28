# Arquitectura del sistema Hermes-Core (estado actual)

Documento maestro de referencia. Describe el sistema **tal como está construido y probado hoy** (piloto Rockers Kumbia), no una visión a futuro. Sirve como descripción general para comparar con arquitecturas alternativas.

---

## 1. Visión general

Plataforma B2B **multi-tenant** de agentes conversacionales para negocios de eventos (bandas, salones, etc.). Cada cliente de negocio (tenant) tiene su propio agente conversacional que atiende a sus clientes finales por WhatsApp: responde preguntas de servicios, verifica disponibilidad en calendario real y genera cotizaciones en PDF — siempre con **aprobación humana** de la comitiva del negocio antes de que nada llegue al cliente final.

**Principio rector:** los agentes son deliberadamente "tontos". No tienen terminal, ni archivos, ni web, ni ejecución de código. Toda la verdad de negocio —precios, disponibilidad, permisos, estado de aprobaciones— vive en una API central (.NET). Los agentes solo conversan y llaman herramientas.

### Jerarquía de componentes

```
                        ┌─────────────────────────────────────┐
                        │  Canales de usuarios                │
                        │  WhatsApp (Meta Cloud API)          │
                        │  Telegram (solo owner, hoy)         │
                        └──────────────┬──────────────────────┘
                                       │
        ┌──────────────────────────────┼──────────────────────────────┐
        │                              │                              │
┌───────▼────────┐          ┌──────────▼──────────┐        ┌──────────▼──────────┐
│ hermes-owner   │          │ hermes-client-      │        │ hermes-client-*     │
│ («Eve», agente │          │ rockers(-demo)      │        │ (un contenedor por  │
│  del dueño)    │          │ (agente por tenant) │        │  tenant cliente)    │
│  rol: Owner    │          │  rol: TenantAgent / │        │                     │
│                │          │       TenantAdmin   │        │                     │
└───────┬────────┘          └──────────┬──────────┘        └──────────┬──────────┘
        │                              │                              │
        │        MCP sobre HTTP (streamable HTTP, path /mcp)           │
        │        autenticado con X-Api-Key por rol/tenant              │
        └──────────────────────────────┼──────────────────────────────┘
                                       │
                        ┌──────────────▼──────────────────┐
                        │  core-api (Core Bridge, .NET 10)│
                        │  - Servidor MCP (/mcp)          │
                        │  - Herramientas de negocio      │
                        │  - Máquina de estados aprobación│
                        │  - Generador de PDF (QuestPDF)  │
                        │  - Integración Google Calendar  │
                        │  - Cuotas y reportes de consumo │
                        │  - REST auxiliar (/quotes/.../pdf)
                        └──────────────┬──────────────────┘
                                       │ EF Core / Npgsql
                        ┌──────────────▼──────────────────┐
                        │  PostgreSQL 18                  │
                        │  schemas platform + tenant      │
                        │  nunca expuesta a internet      │
                        └─────────────────────────────────┘
```

Todo corre en Docker Compose (`infra/docker-compose.phase1.yml`) en una sola máquina hoy (piloto). La decisión de hosting/escalado está documentada por separado en `docs/ARQUITECTURA_INFRAESTRUCTURA.md`.

---

## 2. Los tres roles (modelo de actores)

| Rol | Quién es | Agente / key | Qué puede hacer |
|---|---|---|---|
| **OwnerAdmin** | El dueño de la plataforma (Gustavo) | `hermes-owner` «Eve» por Telegram, con `CORE_API_KEY` | Ver consumo/costos/cuotas de todos los tenants, reportes diarios. No opera el negocio de ningún tenant |
| **TenantAdmin** | La comitiva del negocio cliente | Mismo contenedor del tenant, autenticación por número de WhatsApp autorizado → key admin del tenant | Aprobar/rechazar/ajustar cotizaciones, confirmar o rechazar eventos en calendario, gestionar catálogo y FAQs |
| **TenantAgent** (público) | Clientes finales del negocio | Mismo contenedor del tenant, key de tenant normal | Preguntar servicios/precios, verificar disponibilidad, solicitar cotización. **Nunca** aprueba nada |

El `tenant_id` **siempre** se deriva de la API key autenticada en el servidor — jamás de un dato que envíe el LLM. Esto es una invariante de seguridad: un agente comprometido solo puede operar su propio tenant.

---

## 3. Core Bridge (.NET 10) — el narrow waist

Solución `core-api-dotnet/` en cuatro capas:

| Proyecto | Responsabilidad |
|---|---|
| `CoreBridge.Domain` | Entidades, enums, reglas puras. Sin dependencias |
| `CoreBridge.Application` | Servicios de aplicación e interfaces (puertos): `BookingApprovalService`, `QuotePdfService`, DTOs |
| `CoreBridge.Infrastructure` | Implementaciones: EF Core + migraciones, autenticación por API key, QuestPDF, Google Calendar, seeding, importador de intake, reportes |
| `CoreBridge.Api` | Host ASP.NET: mapeo MCP, middleware de auth/auditoría, endpoints REST auxiliares, CLI (`--seed-only`, `--import-intake`) |

### El servidor MCP

- Endpoint único: `POST /mcp` (streamable HTTP, MCP SDK oficial — `builder.Services.AddMcpServer()` + `app.MapMcp("/mcp")`).
- **Autenticación:** header `X-Api-Key`. El middleware resuelve la key contra `platform_api_keys`, determina rol y `tenant_id`, y lo inyecta en el contexto de la llamada. Las herramientas disponibles dependen del rol:
  - `ClientBookingTools` — herramientas del agente público (catálogo, disponibilidad, crear borrador de reserva, consultar estado, descargar PDF aprobado).
  - `TenantAdminTools` — herramientas de comitiva (listar pendientes, aprobar/rechazar cotización con monto ajustado, confirmar/rechazar calendario, actualizar catálogo).
  - Tools de owner (reportes de uso, pedidos diarios).
- **Auditoría:** cada request lleva actor resuelto (`RequestAuditActor`); las acciones administrativas quedan registradas con quién/cuándo.

### REST auxiliar

- `GET /quotes/{folio}/pdf` — descarga del PDF de cotización. **Solo si la cotización está aprobada por la comitiva**; de lo contrario lo rechaza (cubierto por tests). El agente lo usa para adjuntar el PDF al cliente por WhatsApp.

### Máquina de estados de aprobación (el corazón del negocio)

```
Cliente final pide cotización (por chat)
        │
        ▼
draft  ── comitiva notificada ──►  pending_owner_review
                                       │
                     ┌─────────────────┴─────────────────┐
                     ▼                                   ▼
              quote_approved (con monto,          quote_rejected
               posiblemente ajustado)               (con motivo)
                     │
                     ▼  PDF generado y enviado al cliente final
              client_accepted  (cliente acepta por chat)
                     │
                     ▼  comitiva confirma contra calendario real
              pending_calendar_confirmation
                     │
               ┌─────┴──────┐
               ▼            ▼
           calendar_    calendar_
           confirmed    rejected
               │
               ▼  evento REAL creado en Google Calendar
              (fecha, pin lat/lng, aforo, link de Maps)
```

Reglas invariantes:
- **Nada llega al cliente final sin aprobación humana previa de la comitiva.** Ni el monto, ni el PDF.
- El PDF siempre refleja el monto que la comitiva autorizó (puede ajustarlo al aprobar).
- El calendario se escribe solo tras confirmación humana explícita.
- El cierre comercial lo hace una **llamada del representante** — el sistema prepara todo para que cuando llamen, el cliente ya tenga la cotización en mano.

### Cotización PDF

- Generada en el Core con **QuestPDF** (`QuestPdfQuoteRenderer`), nunca en el agente.
- Branding por tenant leído de la BD: `brand_accent_color` (hex) y `brand_logo` (bytes) en `cat_tenants`. Modelo "Nivel 2" — variación por datos, no por plantillas.
- Contenido: folio, datos del evento (fecha, sede con pin, aforo estimado), desglose (tarifa base + recargo por zona), total, vigencia y condiciones.
- El endpoint no sirve PDFs de cotizaciones no aprobadas — imposible filtrar un documento no autorizado.

### Integración Google Calendar (real, probada)

- **Service account** de la plataforma (JSON montado como secreto en `/run/secrets/gcal.json`).
- **El calendario es propiedad del negocio** (cuenta Google del grupo), compartido al service account con permiso de escritura. Los datos quedan del cliente para siempre.
- Eventos incluyen: pin de ubicación con **latitud/longitud** en el campo location + link de Google Maps en la descripción, aforo estimado, folio de la cotización.
- `ICalendarEventWriter` es el puerto; verificado end-to-end contra calendario real.

### Cuotas y costos (OwnerAdmin)

- `info_usage_logs`: `cost_amount` (NUMERIC) + `cost_currency` (ISO-3: USD, MXN, EUR…). La moneda es explícita, no implícita.
- Cuota por tenant: `monthly_quota_amount` + `monthly_quota_currency` en `cat_tenants`.
- **Enforcement compara solo consumo en la misma moneda de la cuota** — jamás mezcla monedas sin tipo de cambio. Reportes de uso agrupados por moneda.
- Plan completo de seguridad de costos (rate limiting, circuit breaker, dedupe de webhooks, alertas push al owner) documentado en `docs/PLAN_SEGURIDAD_COSTOS.md`.

---

## 4. PostgreSQL — modelo de datos

Una sola base `corebridge`, **sin exposición pública** (bind a `127.0.0.1` incluso en piloto).

### Convenciones duras (de `core-api-dotnet/AGENTS.md`)

- snake_case; prefijos `cat_` (catálogos) e `info_` (transaccional/bitácora); nada de tablas de aplicación en schema `public`.
- Schemas separados: `platform` (tenants, keys, uso, cuotas) vs `tenant` (datos de negocio de cada tenant).
- Toda entidad hereda `AuditableEntity` (created/updated by/at); **soft delete** con `is_active` + filtro global de consulta; montos `NUMERIC`; fechas `TIMESTAMPTZ`.
- Migraciones EF Core versionadas; el upsert del importador usa `IgnoreQueryFilters()` para no duplicar filas soft-deleted.

### Entidades principales

**Schema platform:**
- `cat_tenants` — tenant: nombre, cuota (amount+currency), branding (`brand_accent_color`, `brand_logo` bytes).
- `platform_api_keys` — keys por rol (owner / tenant / tenant-admin) con `tenant_id` derivado.
- `info_usage_logs` — consumo por request: tokens, `cost_amount` + `cost_currency`, timestamp.

**Schema tenant:**
- `cat_event_types` — tipos de evento con tarifa base por tenant.
- `cat_zone_surcharges` — recargos por zona/ubicación.
- `cat_musicians` — plantilla de músicos.
- `info_event_requests` — solicitudes de reserva (fecha, sede, **latitud/longitud**, aforo estimado).
- `info_booking_drafts` / cotizaciones — folio, estado de la máquina de aprobación, monto aprobado, motivo de rechazo.
- FAQ/knowledge — preguntas y respuestas importadas del intake.

---

## 5. Los agentes Hermes — plantillas

Imagen construida desde **Hermes Agent** open-source, personalizada por plantilla. Dos plantillas en el repo:

### `hermes-template/` — agente del dueño («Eve»)

- `SOUL.md.template` — personalidad y reglas duras: copiloto del dueño, español, datos marcados como ficticios en piloto, prohibido inventar cifras (solo lo que devuelven las herramientas), fechas en zona de México.
- `config.yaml.template` — modelo vía OpenRouter, toolsets de ejecución deshabilitados.
- Canal: **Telegram** (bot token + allowlist de usuarios). Dashboard interno en `127.0.0.1:9119`.

### `hermes-client-template/` — agente de tenant cliente

- `SOUL.md.template` + `SOUL_DEMO.md.template` — la personalidad del agente de cara al público del negocio (la variante demo se selecciona con `CLIENT_SOUL_VARIANT=demo`).
- `config.yaml.template` — la pieza de seguridad más importante del sistema:

```yaml
agent:
  max_turns: 10
  disabled_toolsets:
    - terminal      # sin shell
    - browser       # sin navegador
    - file          # sin sistema de archivos
    - code_execution
    - web           # sin internet directo
    - search / skills / vision / computer_use / ...  (lista completa)
platform_toolsets:
  whatsapp_cloud: [clarify, todo]
approvals:
  unattended_mode: deny    # jamás actúa sin aprobación donde aplique
```

- Canal: **WhatsApp Cloud API oficial de Meta** (jamás Baileys ni APIs no oficiales). Credenciales por entorno: `WHATSAPP_CLOUD_PHONE_NUMBER_ID`, `ACCESS_TOKEN`, `APP_SECRET`, `WABA_ID`, verify token; webhook propio en puerto 8090 con política de allowlist.
- Límites de contenedor: 768MB RAM, 0.5 CPU, 150 pids — agentes baratos de operar a escala.

---

## 6. La conexión Hermes ↔ Core (el detalle clave)

### Ida: agente → Core

1. El agente arranca con `CORE_API_KEY` (owner) o `CLIENT_CORE_API_KEY` (tenant) en variables de entorno, más la URL del servidor MCP.
2. Toda decisión de negocio la ejecuta llamando herramientas MCP sobre HTTP al endpoint `/mcp` del Core, enviando la key en `X-Api-Key`.
3. El Core resuelve la key → rol + `tenant_id`. El agente **no puede** suplantar otro tenant ni escalar privilegios: el rol define qué herramientas existen para él.
4. Redes Docker aisladas por tenant: `owner-net`, `client-rockers-net`, `client-rockers-demo-net`. Cada agente ve únicamente al Core — los agentes nunca se ven entre sí, ni siquiera en la misma máquina. PostgreSQL vive solo en `backend-net`.

### Vuelta: Core → agente → usuario

1. Las herramientas devuelven datos estructurados (catálogo, disponibilidad, folio, estado) y el LLM los redacta en lenguaje natural al usuario.
2. Para documentos: el agente descarga el PDF aprobado vía `/quotes/{folio}/pdf` y lo reenvía como documento de WhatsApp.
3. Sentido inverso real (notificaciones push a la comitiva): cuando WhatsApp esté productivo, el Core desencadena y el agente envía mensajes proactivos por plantillas aprobadas de Meta (diseño documentado; el alta de Meta es el bloqueo actual, no la arquitectura).

### Flujo E2E ya probado en vivo

Cliente escribe por WhatsApp → agente captura datos del evento (fecha, sede con coordenadas, aforo) → herramienta crea borrador → comitiva aprueba con monto → PDF generado con branding del tenant desde la BD → agente lo entrega al cliente → cliente acepta → comitiva confirma → evento real en Google Calendar con pin y Maps. 40/40 tests en verde.

---

## 7. El intake — cómo nace el conocimiento de un tenant

```
docs/intake/*.csv          (plantilla canónica versionada en repo: esquema intake-v2)
        │  tools/build_intake_xlsx.py
        ▼
xlsx bootstrap             (artefacto desechable, no versionado)
        │  se sube a Drive y se convierte
        ▼
Google Sheet maestro       (el cliente trabaja aquí; estados borrador/en_revision/aprobado)
        │  exportación a CSV
        ▼
core-intake-import         (servicio compose: --import-intake --tenant-id ...)
        │
        ▼
BD del tenant + agente_faq.md generado  (solo preguntas CON respuesta)
```

- El importador hace **upsert** por código/nombre, desactiva lo que ya no viene, valida fila por fila con errores en español, y es idempotente.
- Las preguntas FAQ sin respuesta quedan excluidas del conocimiento del agente y reportadas como advertencias (~25 pendientes en el piloto real).

---

## 8. Invariantes no negociables (resumen)

1. **El `tenant_id` viene de la API key, nunca del LLM.**
2. **Nada llega al cliente final sin aprobación humana de la comitiva.**
3. **Los agentes no tienen herramientas de ejecución** (terminal/archivos/web/código) — solo conversación + tools MCP.
4. **Los agentes nunca se comunican entre sí** — solo con el Core.
5. **PostgreSQL y el Core no se exponen a internet** — solo el webhook de WhatsApp es público (vía Cloudflare Tunnel en producción).
6. **No secrets reales en el repo** — todo por `.env.local` / archivos montados.
7. **Solo WhatsApp Cloud API oficial de Meta** — jamás APIs no oficiales.
8. **Los montos nunca mezclan monedas** — enforcement por moneda de cuota.

---

## 9. Estado actual vs. pendiente (honestamente)

**Construido y probado:** todo el flujo de aprobación E2E, roles y permisos, Google Calendar real con pin, PDF con branding desde BD, aforo, importador genérico, moneda flexible, reportes de consumo.

**Pendiente (no de arquitectura, de trámites/construcción):** alta productiva de Meta/WhatsApp (credenciales), datos reales de la banda (~25 FAQ), agente interno de comitiva por WhatsApp (canal), enforcement activo de cuota con alertas push, hosting productivo (1 VPS según `ARQUITECTURA_INFRAESTRUCTURA.md`).

---

*Documento generado como referencia de la arquitectura actual para comparación con propuestas alternativas. Repo: `mrguz170/hermes-agents`, rama `devin/whatsapp-cloud-client`.*
