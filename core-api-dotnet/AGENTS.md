# Reglas obligatorias del Core Bridge

Estas reglas son **obligatorias** al generar entidades o información de nuevos
clientes. Están verificadas por `AuditConventionsTests` — romperlas rompe el
build de pruebas.

## 1. Auditoría homologada (todas las tablas de aplicación)

Toda entidad **debe heredar de `AuditableEntity`** (`Domain/Entities`):

```csharp
is_active   →  borrado lógico, NUNCA físico en operación normal
created_at  →  TIMESTAMPTZ, default now()
updated_at  →  TIMESTAMPTZ, lo estampa SaveChanges automáticamente
created_by  →  'sistema' | 'owner' | 'tenant_agent' (vía IAuditActor)
updated_by  →  idem
```

- Todas las entidades llevan `HasQueryFilter(IsActive)` vía `AuditConfig` en
  `CoreBridgeDbContext`. Si una tabla nueva necesita excepción, se documenta en
  el PR — no se omite el filtro.
- `SaveChanges` sella `created_*`/`updated_*`; nunca se escriben a mano.

## 2. Tipos de columna

- Fechas: siempre `TIMESTAMPTZ` (`DateTimeOffset`). El código presenta en la
  zona del negocio (`Reporting:TimeZone`).
- Montos: `NUMERIC` con precisión (`HasPrecision`), nunca `float`/`double`.
- Moneda: columna `currency` ISO-4217 de 3 letras en operaciones; los reportes
  agrupan totales por moneda.

## 3. Nomenclatura de tablas

| Prefijo | Uso | Ejemplos |
|---|---|---|
| `cat_` | Catálogos configurables por tenant | `cat_tenants`, `cat_event_types`, `cat_musicians` |
| `info_` | Información de procesos/relaciones | `info_operations`, `info_booking_drafts` |

Columnas y tablas en `snake_case` (EFCore.NamingConventions — automático, no
escribir nombres a mano en migraciones nuevas).

### Esquemas PostgreSQL por propiedad

Toda tabla debe vivir explícitamente en uno de estos esquemas; no usar `public`
para tablas de aplicación:

| Esquema | Propiedad | Tablas actuales |
|---|---|---|
| `platform` | Control plane de Hermes: tenants, credenciales, despliegues, uso/costo agregado | `cat_tenants`, `cat_api_keys`, `cat_roles`, `cat_permissions`, `cat_role_permissions`, `info_rbac_changes`, `info_owner_panel_sessions`, `info_deployments`, `info_usage_logs` |
| `tenant` | Dominio operativo del negocio cliente | `cat_event_types`, `cat_zone_surcharges`, `cat_musicians`, `info_blocked_dates`, `info_booking_drafts`, `info_event_requests`, `info_operations` |

`tenant` es una separación lógica de propiedad mientras coexisten varios clientes
en una BD compartida; no sustituye aislamiento físico por tenant. Prepara la
migración futura a esquema/BD por tenant. Nuevas tablas de aprobaciones,
cotizaciones, agenda o catálogos del negocio van en `tenant`; nuevas tablas de
billing, provisionamiento, API keys o telemetría de plataforma van en `platform`.

## 4. Reglas transaccionales

- `TenantId` siempre proviene de la API key autenticada; nunca es argumento del
  LLM ni de una herramienta. Las tools owner de control plane pueden recibir un
  `tenant_code` público/no secreto, pero el servidor debe resolverlo al `TenantId`
  interno y aplicar autorización; el código nunca sustituye la autenticación.
- Confirmaciones: folio + código, expiración e idempotencia (repetir devuelve lo
  mismo, sin duplicar). Ningún monto ni apartado llega al cliente sin aprobación
  humana de la comitiva (submit → approve → accept → confirm_calendar).
- Validación de montos, permisos y cuotas siempre en C# — el agente sólo
  presenta lo que el Core calcula.

## 5. Contratos MCP de salida

Estas reglas aplican a los DTOs devueltos directamente por tools MCP; no aplican
a inputs ni a DTOs estrictamente internos:

- Los outputs deben ser contratos totales y estables. No devolver campos string
  nullable: la ausencia se representa con `string.Empty`.
- Las colecciones de salida nunca son null; usar listas vacías.
- Evitar escalares nullable en outputs. Si un valor puede estar ausente, exponer
  un booleano explícito (`HasX`) junto al valor, o un booleano semántico que
  indique cuándo debe ignorarse.
- Los inputs sí pueden ser opcionales/nullable cuando la conversación lo
  requiera, pero deben validarse estrictamente en servidor.
- Toda tool nueva requiere prueba de output schema, prueba de autorización y al
  menos una prueba del caso vacío/ausente. Cambios en outputs existentes deben
  actualizar schemas y agentes/templates afectados.

## 6. Verificación

```bash
cd core-api-dotnet
dotnet build            # 0 advertencias
dotnet format --verify-no-changes
dotnet test             # incluye AuditConventionsTests
```
