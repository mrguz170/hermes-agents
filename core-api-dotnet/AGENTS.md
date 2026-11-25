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

## 4. Reglas transaccionales

- `TenantId` siempre proviene de la API key autenticada; nunca es argumento del
  LLM ni de una herramienta.
- Confirmaciones: patrón `prepare → confirm` con folio + código, expiración e
  idempotencia (repetir devuelve lo mismo, sin duplicar).
- Validación de montos, permisos y cuotas siempre en C# — el agente sólo
  presenta lo que el Core calcula.

## 5. Verificación

```bash
cd core-api-dotnet
dotnet build            # 0 advertencias
dotnet format --verify-no-changes
dotnet test             # incluye AuditConventionsTests
```
