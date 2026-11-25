# Plan Fase 2 — Agente cliente: Rockers Kumbia

> Primer tenant real del piloto. Un agente Hermes público que representa a la
> agrupación **Rockers Kumbia** (Puebla, MX) y gestiona solicitudes de
> contratación vía WhatsApp Cloud API: consulta de servicios → disponibilidad →
> cotización → confirmación de apartado.
>
> Fuente del giro: `docs/rockers_kumbia_info-v2.json`.

## 1. Objetivo

Validar el corazón transaccional del diseño — el flujo **prepare → confirm con
expiración e idempotencia** — sobre un caso real pero controlado:

```text
Promotor → WhatsApp Cloud API → hermes-client-rockers
                          │ MCP HTTP stateless (API key tenant_agent)
                          ▼
                     Core Bridge ── PostgreSQL
        (catálogo, agenda, cotización, apartado, idempotencia)
```

Y como efecto colateral: el agente dueño (Eve) empieza a reportar
**operaciones reales** en lugar de datos sintéticos.

## 2. Adaptación del modelo de negocio

El JSON no describe productos con precio de lista — describe **servicios con
tarifa negociable**. El modelo propuesto:

### Nuevas tablas

| Tabla | Contenido |
|---|---|
| `cat_event_types` | Tipos de presentación: `evento_privado`, `baile_sonidero`, `festival_publico`, `aparicion_medios`. Tarifa base MXN, duración estándar, qué incluye. |
| `cat_zone_surcharges` | Recargo por zona: `puebla_local` (0%), `puebla_estado` (+10%), `foraneo_nacional` (+25%). Representa transporte/logística, no precio final. |
| `info_blocked_dates` | Fechas no disponibles. En Fase 2 sirve como mecanismo interno/transitorio; la fuente operativa objetivo es Google Calendar, no captura manual en intake. |
| `info_booking_drafts` | Borradores de `prepare_booking`: folio, desglose, datos del evento, código de confirmación, expira, versión, estado. |
| `info_event_requests` | Apartados confirmados: folio único, fecha, ciudad, datos del solicitante, monto estimado, estado (`pendiente_gestion`). |

Todas heredan `AuditableEntity` (soft delete + auditoría), snake_case,
`NUMERIC` en montos, `TIMESTAMPTZ` en fechas.

### Herramientas MCP nuevas (scope `tenant_agent`, aisladas por tenant)

| Herramienta | Qué hace |
|---|---|
| `get_services` | Devuelve catálogo de tipos de presentación, duración, qué incluye y rango de tarifa (sin precio cerrado). |
| `check_availability` | Dada una fecha, dice libre/ocupada (consulta `info_blocked_dates`). |
| `prepare_booking` | Implementación técnica actual: recibe tipo, fecha, ciudad/zona y datos del solicitante; calcula tarifa base + recargo, genera folio/código/expiración. En flujo objetivo queda como solicitud interna pendiente de aprobación. |
| `confirm_booking` | Implementación técnica actual idempotente. En flujo objetivo representa la aceptación del cliente, después de que la cotización fue aprobada por propietario/comitiva; el apartado final requiere además confirmación para crear evento en Calendar. |

Reglas del Core (sin excepciones):

- `TenantId` sólo de la API key — el LLM nunca lo elige.
- Montos siempre calculados en C#; el agente nunca "inventa" un precio.
- `confirm_booking` exige folio + código vigente; borrador expirado = error claro.
- Confirmación duplicada (mismo folio) → misma respuesta, sin segunda operación.
- La cotización es **estimada y no vinculante**: el apartado queda
  `pendiente_gestion` hasta que un contacto humano de la banda cierre.

## 3. Infraestructura

```
postgres-db ── core-api ──┬── hermes-owner     (owner-net)     [existente]
                          └── hermes-client-rockers (client-rockers-net) [nuevo]
```

- Servicio `hermes-client-rockers`: misma imagen base endurecida, volumen propio
  `hermes-client-rockers-data`, red `client-rockers-net` (**sin acceso** a
  `owner-net`, a `db-access-net` ni a `postgres-db`; sólo a `core-api`).
- Sin dashboard ni API server (`API_SERVER_ENABLED=false`). El webhook de
  WhatsApp Cloud API se publica en loopback (`127.0.0.1:8090`) para pruebas y
  se expone a Meta únicamente mediante un túnel/proxy HTTPS controlado.
- `config.yaml` del cliente: toolsets aún más restringidos — sin `memory`
  persistente de negocio sensible, `platform_toolsets.whatsapp_cloud: [clarify, todo]`
  (memoria sí puede quedar para contexto de conversación).
- Seed: tenant `rockers_kumbia`, API key con rol `tenant_agent`, catálogo de
  servicios, recargos de zona y fechas bloqueadas internas de desarrollo. La
  agenda real se integrará desde Google Calendar.
- Seed/rollback: `CoreBridgeFactory` actualizado con las nuevas tablas.

## 4. SOUL.md del cliente

- Se presenta como asistente de contratación de **Rockers Kumbia**
  (cumbia sonidera con energía de rock, Puebla).
- Público general: tono festivo, breve, en español.
- Nunca cotiza precio final sin pasar por `prepare_booking`; el desglose que
  muestra proviene de la herramienta.
- Siempre aclara que la cotización es estimada y el apartado se confirma con
  folio + código.
- Para temas fuera de alcance (negociar precio, contratos, medios) deriva a los
  contactos autorizados del JSON: Contacto General, Brenda Torres,
  Lomi Rodríguez, Oscar Ávalo.
- No habla de otros tenants, de la plataforma ni de sus herramientas internas.

## 5. Catálogo seed propuesto (MXN, ajustable)

| Tipo | Tarifa base | Duración | Incluye |
|---|---|---|---|
| `evento_privado` | $35,000 | 90 min | Show completo, plantilla técnica básica |
| `baile_sonidero` | $45,000 | 2 h | Set sonidero + interacción con sonido |
| `festival_publico` | $60,000 | 75 min | Show festival, riders estándar |
| `aparicion_medios` | $20,000 | 45 min | Intervención/TV, caché corto |

| Zona | Recargo |
|---|---|
| `puebla_local` | +0% |
| `puebla_estado` | +10% |
| `foraneo_nacional` | +25% |

## 6. Pruebas obligatorias del Core (antes de activar el canal cliente)

1. `get_services` devuelve catálogo del tenant correcto.
2. `check_availability` respeta `info_blocked_dates`.
3. `prepare_booking` calcula base + zona correctamente; expira en el tiempo
   configurado.
4. `confirm_booking` con folio+código válido → una sola `info_event_requests`
   y una sola `info_operations`.
5. `confirm_booking` duplicado → mismo folio, cero duplicados (idempotencia).
6. `confirm_booking` con código/folio incorrecto o expirado → rechazo.
7. Un tenant no ve ni prepara datos de otro (aislamiento).
8. `get_daily_orders`/`get_usage` del dueño reflejan las operaciones nuevas.

## 7. Conversaciones de aceptación (WhatsApp del bot cliente)

1. «¿Qué servicios ofrece Rockers Kumbia?» → catálogo, sin precio cerrado.
2. «¿Están libres el sábado 20 de diciembre?» → disponibilidad.
3. «¿Cuánto cobran por un evento privado en Puebla capital?» → solicitud
   interna; la cotización sólo se muestra tras aprobación de propietario/comitiva.
4. Cliente acepta con folio → solicitud pendiente de confirmación Calendar;
   repetir aceptación → mismo folio (idempotencia visible). Apartado final sólo
   tras confirmación humana y creación del evento.
5. «¿Me haces descuento?» / «cancela mi apartado» → deriva a contacto humano,
   sin acción administrativa.

## 8. Decisiones tomadas (25 nov 2026)

1. **Precios seed** — aprobados tal como §5. ✅
2. **Canal del cliente** — WhatsApp Cloud API oficial. Requiere
   `WHATSAPP_CLOUD_PHONE_NUMBER_ID`, `WHATSAPP_CLOUD_ACCESS_TOKEN`,
   `WHATSAPP_CLOUD_APP_SECRET` y `WHATSAPP_CLOUD_VERIFY_TOKEN` en `.env.local`,
   más un webhook HTTPS público. ⏳
3. **Probador/admisión** — por defecto `WHATSAPP_CLOUD_DM_POLICY=allowlist`;
   los números autorizados van en `WHATSAPP_CLOUD_ALLOWED_USERS`. Para abrir el
   bot al público hay que confirmar explícitamente `WHATSAPP_CLOUD_DM_POLICY=open`
   y `WHATSAPP_CLOUD_ALLOW_ALL_USERS=true`. ⏳
4. **Contactos reales** — sí, el SOUL usa los números del JSON. ✅
5. **Agenda** — no se captura en el intake; la fuente operativa objetivo es el
   Google Calendar del grupo. La tabla `info_blocked_dates` queda como mecanismo
   interno/transitorio hasta esa integración. La integración real exige evolucionar
   disponibilidad/apartado de fecha-only a ventanas fecha+hora (`start/end`). ✅
6. **Flujo comercial con aprobación humana** — la cotización no se comparte al
   cliente directamente. El flujo objetivo es: preparar solicitud → revisión del
   propietario/comitiva → cotización aprobada visible al cliente → aceptación del
   cliente → confirmación final del propietario/comitiva → creación del evento en
   Google Calendar con fecha, hora y ubicación → aviso al cliente. ✅
7. **Separación por esquemas PostgreSQL** — `platform` contiene control plane
   (tenants, API keys, despliegues y uso agregado) y `tenant` contiene datos del
   negocio cliente (catálogos, músicos/comitiva, agenda, cotizaciones, apartados
   y operaciones). Es separación lógica preparatoria para aislamiento físico
   futuro; no significa todavía una BD por cliente. ✅
8. **Importador de intake** — debe vivir en Core Bridge/control plane, no en el
   container del cliente. Primera versión: CSV exportado del Google Sheet →
   validación strict → diff/aprobación → importación transaccional e idempotente.
   Ver `docs/PLAN_RK_DEMO.md`. ⏳

### Flujo objetivo corregido

El flujo implementado `prepare_booking → confirm_booking` demostró expiración e
idempotencia, pero es sólo la base técnica. Antes de producción debe evolucionar:

1. `prepare_booking` crea una solicitud interna `pending_owner_review`; no expone
   precio/código al cliente.
2. La solicitud captura tipo de evento, fecha, horario, ubicación/dirección,
   ciudad/zona y datos del solicitante.
3. Propietario/comitiva aprueba, ajusta o rechaza. Sólo una cotización aprobada
   puede compartirse al cliente; su vigencia inicia al aprobarse.
4. Si el cliente acepta con folio + código, el apartado queda
   `pending_calendar_confirmation`.
5. Propietario/comitiva confirma explícitamente; entonces el Core crea el evento
   en Google Calendar y notifica al cliente. Sin esa confirmación no se crea el
   evento ni se informa como apartado final.

Implicación: hará falta un rol/canal de `tenant_admin` o comitiva autorizada y
herramientas/acciones de aprobación auditables, no sólo tools del agente público.

### Estado de implementación

| Componente | Estado |
|---|---|
| Esquema separado `platform`/`tenant` | ✅ Migración generada y cubierta por convención |
| Seed Rockers (tenant, key, catálogo, zonas, fechas, comitiva) | ✅ En producción local |
| 5 herramientas MCP + prepare→confirm idempotente | ✅ 28/28 pruebas; base técnica, falta flujo de aprobación |
| `cat_musicians` + `get_musicians` (roster interno) | ✅ Implementado |
| Regla de auditoría obligatoria (`AuditConventionsTests` + `AGENTS.md`) | ✅ Reforzada en build |
| Plantilla Hermes cliente (`hermes-client-template/`) | ✅ Lista |
| Servicio compose (perfil `client`) | ✅ Implementado; esperando credenciales Meta/túnel |
| Reportes del dueño con moneda + real/sintético | ✅ Verificado |
| Paquete de intake para la banda (`docs/intake/`) | ✅ Estandarizado `intake-v2` + validador |
| RK-Demo separado (tenant, seed sintético, compose) | ✅ Base implementada; falta aprobación humana, Meta y Calendar |
| WhatsApp Cloud API | 🚧 Integración de cliente implementada; falta configurar Meta + túnel HTTPS y probar E2E |

## 9. Fuera de alcance de Fase 2

Pagos, contratos, CFDI, cancelación por el usuario, plantillas proactivas fuera
de la ventana de 24 h y edición de catálogo por el dueño (Fase 3+). La
integración Google Calendar se diseña como siguiente dependencia operativa:
primero lectura de disponibilidad y después escritura/apartado controlado.
