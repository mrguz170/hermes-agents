# Briefing — contexto para sesión cloud

> Este documento transfiere el contexto del piloto a una sesión de Devin en la
> nube. Léelo completo antes de tocar código.

## Qué es este proyecto

Plataforma B2B multi-tenant: **Hermes** (agentes conversacionales en Docker) +
**Core Bridge** (.NET 10, ASP.NET Core + PostgreSQL) + **MCP HTTP stateless**.
Un tenant = un contenedor Hermes aislado por red, que habla con el Core vía MCP
con API key (el `TenantId` sale de la key, nunca del LLM).

## Estado actual (al generar este briefing)

| Componente | Estado |
|---|---|
| Agente dueño "Eve" (Telegram + dashboard) | ✅ Producción local del dueño |
| Core: reportes, auth, cuotas, auditoría, soft-delete, esquemas `platform`/`tenant` | ✅ 35/35 tests |
| Agente cliente **Rockers Kumbia** (contratación de shows) | ✅ Core completo; WhatsApp Cloud API implementado, pendiente alta en Meta + túnel |
| prepare→confirm idempotente (folio+código, 30 min) | ✅ Verificado E2E |
| Paquete de intake para la banda | ✅ `docs/intake/` estandarizado `intake-v2` + validador; agenda fuera del intake |
| WhatsApp cliente | 🚧 Cloud API oficial; falta configurar credenciales Meta y webhook público |
| RK-Demo | 🚧 Tenant/seed/compose separados + flujo de aprobación humana implementado y probado E2E; falta Meta, Calendar real y encendido E2E |
| Admisión WhatsApp | ✅ Lista blanca por defecto; apertura pública queda como decisión explícita |

## Documentos de referencia (orden de lectura)

1. `core-api-dotnet/AGENTS.md` — **reglas obligatorias** (auditoría, tipos,
   nomenclatura `cat_`/`info_`, transacciones). Violarlas rompe el build.
2. `docs/PLAN_FASE2.md` — plan + estado de implementación + decisiones.
3. `docs/GUIA_FASE1.md` — arquitectura completa, redes, comandos.
4. `docs/PLAN_RK_DEMO.md` — plan de RK-Demo, separación demo/producción e importador de intake.
5. `docs/ANALISIS_HERMES_ROCKERS.md` — alcance MVP y roadmap.
6. `docs/rockers_kumbia_info-v2.json` — fuente del negocio.

## Estructura

```
core-api-dotnet/   Solución .NET 10 (Domain/Application/Infrastructure/Api + tests)
hermes-template/   Imagen+config del agente DUEÑO (Eve)
hermes-client-template/  Imagen+config del agente CLIENTE (Rockers Kumbia)
infra/             docker-compose.phase1.yml, guías, .env.example
docs/              JSON del negocio, análisis, intake/ (esquema), cliente/ (guías)
tools/             utilidades internas (`validate_intake.py`)
```

## Cómo verificar

```bash
cd core-api-dotnet
dotnet build && dotnet format --verify-no-changes && dotnet test
# 0 advertencias, 35/35 pruebas (Testcontainers levanta postgres:18.1 solo)
```

El stack completo también corre en la VM con:
`docker compose -f infra/docker-compose.phase1.yml --env-file infra/.env.local up -d --build`
(necesita `.env.local` creado desde los secrets — ver abajo).

## Secretos que NO están en el repo (intencional)

`.env.local` está gitignored. La sesión cloud los obtiene de los secrets del
workspace de Devin o crea valores de desarrollo nuevos:

- `POSTGRES_PASSWORD`, `CORE_API_KEY` (owner, ≥32 chars), `CLIENT_CORE_API_KEY`,
  `CLIENT_DEMO_CORE_API_KEY` para RK-Demo
- `OPENROUTER_API_KEY`, `OPENROUTER_MODEL`, `OPENROUTER_FALLBACK_MODEL`
- `DASHBOARD_USER/PASSWORD/SESSION_TOKEN`
- `WHATSAPP_CLOUD_PHONE_NUMBER_ID`, `WHATSAPP_CLOUD_ACCESS_TOKEN`,
  `WHATSAPP_CLOUD_APP_SECRET`, `WHATSAPP_CLOUD_VERIFY_TOKEN` y, para el túnel,
  `CLOUDFLARE_TUNNEL_TOKEN`; RK-Demo usa las variantes `WHATSAPP_CLOUD_DEMO_*`
  y `CLOUDFLARE_DEMO_TUNNEL_TOKEN`
- ⚠️ `TELEGRAM_BOT_TOKEN`: **NUNCA reusar el de producción local** — dos
  consumidores de polling en el mismo bot se roban mensajes. El cliente ya no
  usa Telegram; el dueño sí.

## Trabajo pendiente (orden sugerido)

1. Implementar importador MVP de intake en el Core: Google Sheet maestro →
   exportación CSV → validación `--strict` → diff/aprobación → seed transaccional.
   Vive en Core/control plane, no en containers de cliente; ver `docs/PLAN_RK_DEMO.md`.
2. Configurar Google Calendar real: credenciales OAuth/service account en
   `GoogleCalendar:ServiceAccountJson` y `GoogleCalendar:CalendarId` del Core;
   el escritor ya está implementado pero falla explícitamente sin credenciales.
   Pendiente después: migrar `check_availability` de fecha-only a fecha+hora.
3. Completar RK-Demo E2E: base tenant/seed/compose + aprobación humana ya
   implementados; faltan reset probado, credenciales reales, Meta de prueba
   y Calendar real.
4. Completar alta de WhatsApp Cloud API (Meta Business, token permanente,
   Cloudflare Tunnel, webhook `messages`) y probar E2E.
5. Canal operativo para la comitiva (agente interno o mini-app) que use las
   tools `TenantAdmin` ya implementadas en el Core.
6. Tools de administración para Eve/comitiva (`get_tenant_bookings`,
   `update_client_soul`, aprobaciones auditables) — Fase 3, operar sin DBeaver.
8. PWA móvil operativa — futura capa de experiencia para notificaciones,
   aprobaciones, presupuestos y folios; no prioridad inmediata ni app nativa.
9. Decidir cuándo abrir WhatsApp al público (`WHATSAPP_CLOUD_DM_POLICY=open`
   más `WHATSAPP_CLOUD_ALLOW_ALL_USERS=true`).

## No hacer

- No subir secrets reales al repo.
- No exponer `postgres-db`/`core-api` fuera de `127.0.0.1` en producción local.
- No agregar toolsets de ejecución (terminal/file/web/browser) a los agentes —
  el modelo de amenaza está en `README.md` y `AGENTS.md`.
