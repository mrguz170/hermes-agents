# Mejoras de Hermes — backlog priorizado

> Backlog vivo de mejoras post-piloto. Creado 28-nov-2026. Cuando una mejora se
> implementa, se tacha aquí con fecha y commit. El roadmap anterior vive en
> `ANALISIS_HERMES_ROCKERS.md` §4; lo nuevo se registra en este documento.

## M1. Canal de aprobación nativo en WhatsApp (prioridad: inmediata post-piloto)

**Visión (definida por el dueño del producto, 28-nov-2026).** La aprobación de
cotizaciones debe ocurrir dentro de WhatsApp, sin apps ni canales extra:

1. El cliente crea una solicitud con el agente público.
2. El sistema genera la **cotización preliminar en PDF** (antes de aprobar —
   hoy el PDF sólo existe después de aprobada).
3. El dueño/comitiva recibe el PDF **en su propio WhatsApp** para revisarla.
4. Ahí mismo se le presentan acciones: **aceptar, cancelar, mandar mensaje al
   cliente, o ajustar con lenguaje natural** (p. ej. "en 30 mil porque es
   compa").
5. La acción se ejecuta sobre la máquina de estados existente — nada cambia en
   el dominio.

**Lo que ya existe y se reusa:** máquina de estados completa
(submit → approve → accept → confirm_calendar), PDF de cotización, ajuste de
monto con notas (`adjustedTotalMxn`), tools de administración, validación de
roles en servidor.

**Lo que hay que construir:**

| # | Pieza | Notas técnicas |
|---|---|---|
| 1 | Notificación proactiva al aprobador | Hoy el sistema nunca inicia contacto; es capacidad nueva. Fuera de la ventana de 24 h exige **templates pre-aprobados por Meta** (trámite + costo por mensaje) |
| 2 | Envío del PDF como documento WhatsApp | Upload a la media API de Meta + mensaje documento |
| 3 | Botones interactivos | Máximo 3 por mensaje (hay 4 acciones: resolver con lista o flujo en dos pasos). El tap regresa como webhook con payload — mapear a acciones determinísticas |
| 4 | Enrutamiento por remitente | Todo entra por el mismo número: si el remitente es el aprobador registrado del tenant → flujo de aprobación; cualquier otro → agente público. **La validación es por número en servidor, nunca por prompt** (mismo principio que A2) |
| 5 | Acciones de botón determinísticas fuera del LLM | Los taps se procesan en la capa gateway/Core sin pasar por el agente; el LLM sólo interviene para entender los ajustes en lenguaje natural del aprobador |
| 6 | Relé de mensajes dueño ↔ cliente | Reenviar texto del aprobador al chat del cliente dentro de la ventana de 24 h |

**Decisión de negocio que bloquea el diseño (tomar antes del trámite de Meta):**
el número principal de la banda ¿se convierte en bot o sigue humano? Un número
registrado en Cloud API deja de funcionar como WhatsApp personal. Si se
convierte, el aprobador necesita recibir notificaciones en **otro** número
personal. Si se conserva humano, el bot estrena número nuevo y los clientes ya
no escriben al número que conocen.

**Interim ya construido (piloto):** el mismo circuito opera en Telegram con el
agente `hermes-client-rockers-comitiva` (perfil `client-comitiva` del compose):
revisión de pendientes, aprobar/rechazar, ajuste en lenguaje natural, PDF como
documento nativo. En Telegram no hay ventanas de 24 h ni costo por template.

**Estimación de tamaño:** la feature más grande del sistema hasta ahora
(supera todo lo pre-piloto). No iniciar antes del lanzamiento; sí es el
candidato principal para la primera iteración post-piloto, porque cada banda
futura pedirá exactamente esto.

## M2. Notificación proactiva en Telegram (interim barato de M1)

Mientras M1 no exista: worker pequeño que vigile `get_pending_quote_requests` /
`get_pending_calendar_confirmations` y avise al aprobador por Telegram Bot API
(POST directo, sin LLM, gratis, sin ventanas ni templates). Acotado; evaluar
tras la primera semana de piloto según volumen real de solicitudes.

## Referencias a otros tracks de mejora

- Seguridad de costos (rate limit, dedupe, medición real de uso, circuit
  breaker): `PLAN_SEGURIDAD_COSTOS.md` — va con el alta de Meta.
- Monolito modular y hoja de ruta por fases (entitlements, giro vertical,
  onboarding sin C#): decisión documentada en el análisis de arquitectura
  modular (nov-2026) — post-piloto.
- FAQ en base de datos + tool de conocimiento: hoy el FAQ se incrusta
  manualmente en el SOUL al aprovisionar (ver marcador en
  `hermes-client-template/SOUL.md.template`).

## M3 — Reintroducir white-label branding como concern separado

**Estado:** pendiente — evaluar cuando nazca el segundo cliente.
Las columnas `brand_logo`/`brand_accent_color` se retiraron de `cat_tenants`
(29-nov-2026) por decisión del dueño: son información complementaria, no básica
del cliente. El PDF de cotización usa branding neutro constante en código
(`QuestPdfQuoteRenderer`). Cuando haya un segundo cliente real, reintroducir
como tabla separada `tenant.tenant_branding` (1:1 con tenant) — nunca de vuelta
en el catálogo básico. El logo de RK se conserva en `infra/branding/rk-logo.jpg`
para ese momento.

## M4 — RBAC configurable: catálogo de roles + permisos + panel de control

**Estado:** IMPLEMENTADO — la migración configurable, la matriz inicial, el
enforcement por permisos, `tenant_code`, la administración backend con
auditoría/anti-lockout y el panel mínimo owner dentro del Core
(`http://127.0.0.1:5080/owner/`, sesiones por cookie HttpOnly + CSRF en
`platform.info_owner_panel_sessions`) están en la rama de trabajo. Ya no se
trata como hito enterprise indefinido.

**Visión actualizada:** sustituir la matriz rol↔función hardcodeada en C# por un
catálogo configurable, sin mezclar autorización con política operativa de keys:

1. `platform.cat_roles` — catálogo de roles system/custom; `cat_api_keys` tendrá
   FK `role_id`.
2. `platform.cat_permissions` y `platform.cat_role_permissions` — permisos por
   recurso/acción/scope; fila activa como grant y default-deny.
3. `ApiKey` conserva una **audiencia operativa** independiente del rol
   (`platform`, `tenant_public`, `tenant_internal`). Esa audiencia controla
   cuota/pausa/aislamiento; el rol configurable sólo controla permisos. Esto
   evita que un rol custom eluda enforcement operativo.
4. Panel mínimo dentro del Core para ver la matriz, crear roles custom y
   asignar roles a keys — no depende de un dashboard externo inexistente.
5. `platform.info_rbac_changes` auditando grants/revokes/asignaciones con motivo.

**Riesgos obligatorios a mitigar:** permisos editables en runtime pueden abrir
puertas silenciosamente. Se requiere default-deny, scopes `tenant`/`platform`,
auditoría, cache con invalidación, protección anti-lockout owner, defaults
sembrados por migración y tests de la matriz efectiva.

**Implementación backend actual:** los roles system `owner_admin`, `tenant_agent`
y `tenant_admin` tienen GUIDs estables y matriz sembrada por migración. Las keys
conservan `role` legacy temporalmente para compatibilidad, pero la autorización
usa `role_id`; pausa y cuota dependen exclusivamente de `audience`. Los permisos
tenant/platform se evalúan con default-deny y los cambios de roles/grants se
registran en `platform.info_rbac_changes`.

**Fuera de la primera implementación:** SSO/usuarios de panel enterprise,
creación/rotación de API keys, precios/planes comerciales y un motor de
entitlements por cliente. Las include-lists de Hermes siguen siendo capa de
exposición UX, nunca autorización.

## M5 — Pipeline de usage logging real (A2/A3) (IMPLEMENTADO, pendiente key)

**Estado:** IMPLEMENTADO 1-dic-2026 — commit `ae3ba19`; pendiente únicamente la
activación operativa con una **management key** real de OpenRouter y la primera
verificación de importación en VPS. No se marca TERMINADO hasta ver consumo real en
`get_usage`/BD.

Implementado en Core:
1. Hosted service que consulta `GET /api/v1/activity` cada
   `OPENROUTER_USAGE_POLL_INTERVAL_MINUTES` (default 30) usando
   `OPENROUTER_MANAGEMENT_KEY`; `OPENROUTER_USAGE_API_KEY_HASH` es opcional.
2. Ventanas idempotentes en `platform.info_usage_logs` con `external_key` SHA-256
   por fecha UTC+modelo+permaslug+endpoint+provider; reimportar actualiza la misma
   fila y no duplica consumo.
3. MVP de atribución: todo el consumo importado se asigna a tenant-zero
   (`PlatformIds.PlatformTenantId`) mientras no exista mapeo tenant ↔ hash de key.
4. `get_usage` ya distingue datos reales (`IsSynthetic=false`) y el enforcement
   existente de cuota consume los mismos `UsageLogs` para llaves `TenantAgent`.
5. Configuración y runbook actualizados. Validación local: build sin advertencias,
   `dotnet format --verify-no-changes`, 46/46 tests.

Bloqueo operativo correcto: la `OPENROUTER_API_KEY` usada por los agentes es una key
de inferencia y no habilita `/activity`; hay que crear una management key separada en
OpenRouter y guardarla como `OPENROUTER_MANAGEMENT_KEY` en `infra/.env.local` antes de
recrear `core-api`.

## M6 — Fix de schema en tools de calendario (TERMINADO)

**Estado:** TERMINADO 30-nov-2026 — commit `7d6817e`; detectado en producción por
Eve, corregido en Core y validado después con tests de calendario y una lectura real
de agenda desde Telegram.
Las respuestas de `list_calendar_events` rompían la validación de esquema del cliente
MCP: campos nullable (`location`, fechas en eventos de día completo) se omitían del
JSON pero el esquema los marcaba requeridos. Fix aplicado: campos no-nullable en
`CalendarEventInfo` y `AgendaEventItem` (Location, Description, StartAt, EndAt,
HtmlLink — sin tocar `CalendarUpdateInput`), defaults `string.Empty` en el writer,
helper `ResolveEventTime` para eventos de día completo (usan `Date` en vez de
`DateTimeDateTimeOffset`) con zona horaria del tenant, salida `AgendaEventResult`
homologada sin nullable, y en `FakeCalendarEventWriter` sin el chequeo
`x.StartAt is null` del Where.

## M7 — Endurecer despliegue: pasos manuales al runbook (TERMINADO)

**Estado:** TERMINADO 30-nov-2026 — lecciones integradas en
`RUNBOOK_DESPLIEGUE_VPS.md` (copia de `gcal.json`, actualización con
`--force-recreate`, orden core-api → agentes y visibilidad de tools MCP).
Lecciones del despliegue 30-nov-2026:
1. `gcal.json` debe copiarse por scp al VPS (no está en git) — si falta, Docker crea
   un directorio vacío fantasma y el mount rompe el contenedor.
2. Tras `up -d --build` verificar que los contenedores realmente se recrearon
   (`Running` ≠ recreado; usar `--force-recreate` o `restart`).
3. Eve/hermes cachea schemas MCP en sesiones vivas: si core-api se actualiza,
   reiniciar los agentes DESPUÉS de que core-api esté arriba. `/reload-mcp` existe
   en Telegram, pero invalida prompt cache; para despliegues el restart es la vía
   reproducible.
4. Visibilidad de tools ≠ carga: `mcp_servers.core.tools.include` filtra antes del
   registro — una tool nueva no aparece si no se amplía/quita la whitelist. Si ya
   está registrada pero el agente no la ve directamente, Tool Search/progressive
   disclosure la difiere tras `tool_search`; para catálogos pequeños evaluar
   `tools.tool_search.enabled: off`. El bootstrap sobrescribe `/opt/data/config.yaml`
   desde el template en cada arranque, así que el cambio durable va en los templates,
   no editando el dashboard.

## M8 — Separar agenda personal y agenda operativa de plataforma

**Estado:** pendiente — decisión conceptual registrada 30-nov-2026; no urgente para
el piloto, pero importante antes de usar Eve como agenda de negocio.

Hoy tenant-zero resuelve un solo calendario, así que Eve no puede distinguir una
cita personal (“cita al médico”) de una operación de plataforma (“deploy de cliente
X”) como destinos separados. Diseño recomendado:

1. Scopes server-side `personal` y `ops`/`plataforma`, cada uno resuelto a un
   calendario configurado; nunca pasar `calendarId` ni `tenantId` crudo al LLM.
2. Mantener `tenant_booking` separado: el Calendar del cliente es fuente de
   disponibilidad/eventos del negocio cliente y no debe recibir operaciones internas
   de plataforma.
3. Preferir tools separadas (`create_personal_calendar_event`,
   `create_ops_calendar_event`, etc.) sobre un parámetro `calendar_scope`, porque
   las include-lists son el control interim de capacidades.
4. Empezar con leer/crear; editar sólo con confirmación explícita; borrar queda
   fuera del MVP por destructivo.
5. Toda escritura debe confirmar destino, título, fecha/hora inicio/fin y
   ubicación/modalidad. Para operaciones de clientes, evaluar auditoría e
   idempotencia server-side antes de depender de esto operativamente.
6. Cuando M4/RBAC se construya, el recurso debe incluir scope
   (`calendar.personal.create`, `calendar.ops.create`); un permiso único
   `calendar → crear` no bastará.

Riesgo inmediato de configuración: si `OWNER_CALENDAR_ID` queda vacío, Eve usa
`GCAL_CALENDAR_ID` global como respaldo, lo que puede mezclar agenda personal con un
calendario de demo/operación. Además el seed sólo escribe `OwnerCalendarId` al crear
tenant-zero; no corrige una BD ya existente al cambiar la env posteriormente.

## M9 — Atribución multi-tenant real de costos OpenRouter

**Estado:** pendiente — documentado como follow-up de M5; no forma parte del
plan activo de calendario/RBAC/Eve salvo decisión posterior.

Hoy todos los agentes comparten la misma key de inferencia OpenRouter y el
importador asigna el consumo al tenant de atribución configurado. Por tanto
`get_usage` no puede separar costo real por tenant. Diseño pendiente:

1. Crear una key OpenRouter por tenant/agente o workspace, con límite y periodo
   de reset propio.
2. Persistir únicamente metadatos seguros del mapeo tenant ↔ hash/workspace de
   key; nunca plaintext de secretos en BD ni respuestas MCP.
3. Importar `/activity` filtrando/agrupando por hash/workspace y registrar el
   tenant correcto en `platform.info_usage_logs`.
4. Actualizar enforcement y reportes owner para distinguir consumo real por
   tenant de consumo plataforma/demo.

La API de OpenRouter sí ofrece management keys y creación de keys con límites,
así que el bloqueo principal es diseño operativo y manejo seguro de secretos, no
viabilidad técnica.

## M10 — Disponibilidad booking desde Google Calendar

**Estado:** EN CURSO — especificación aprobada en el plan activo de
calendario/RBAC/Eve. La implementación previa descrita en una sesión anterior no
existe en esta copia del workspace y se reimplementará.

Regla de negocio aprobada:

1. `check_availability` exige `date`, `startTime` y `endTime`; el agente cliente
   debe preguntar fecha y horario antes de consultar.
2. Google Calendar del tenant es la única fuente operativa de disponibilidad.
   `info_blocked_dates` queda deprecada y el runtime deja de leerla.
3. Eventos de todo el día bloquean cualquier horario de la fecha.
4. Eventos con hora bloquean únicamente si traslapen con la ventana solicitada;
   eventos adyacentes no cuentan como conflicto y eventos cancelados se ignoran.
5. `submit_booking_request` repite la validación antes de crear la solicitud.
   Por decisión explícita, `confirm_calendar_event` no revalida conflictos en
   esta iteración: la confirmación final sigue siendo criterio humano de la
   comitiva.
6. Tenant sin `calendar_id` configurado debe producir error explícito de
   configuración, nunca una respuesta “disponible”.
7. La respuesta pública no expone títulos ni detalles privados de eventos.

Nota operativa: si una BD existente tiene filas reales en `info_blocked_dates`,
deben revisarse y convertirse manualmente a eventos de Google Calendar antes de
depender exclusivamente de la nueva disponibilidad.

## M11 — Monitoreo operativo read-only para Eve

**Estado:** BACKEND IMPLEMENTADO en la rama de trabajo — Eve ya cuenta con
tools owner de lectura para funnel, trazabilidad e inventario.

Capacidades agregadas:

1. `get_booking_funnel` — snapshot agregado por tenant y etapa canónica de
   booking, con contadores, antigüedad del pendiente más viejo, totales
   aprobados por moneda y hasta 20 pendientes redacted cuando se solicita.
2. `find_booking` — trazabilidad puntual por folio con etapa, estado interno,
   fecha/horario/ciudad y link de Calendar cuando exista.
3. `get_tenant_inventory` — código/nombre/status, cuota, timezone, si Calendar
   está configurado, conteos de catálogo, estado de keys por prefijo/audiencia/rol
   y `configurationIssues` operativos.

Reglas de seguridad:

- Permisos platform específicos y default-deny vía RBAC M4.
- `tenantCode` público como filtro; nunca `tenantId`/GUID como input/output.
- Sin teléfonos, contactos, transcripciones, Calendar IDs ni secretos.
- El agregador de etapas es booking-first y reusable; no es todavía un motor
  workflow universal ni analítica exacta de conversión histórica.

### Nota operativa 2026-12-04 — retiro de `rockers-demo`

El tenant `rockers-demo` quedó retirado del despliegue soportado: el seeder ya no
lo crea, compose ya no incluye su agente/túnel/red/volumen y la variante
`CLIENT_SOUL_VARIANT=demo` falla explícitamente si se intenta usar. Los datos que
ya existan en una BD real deben retirarse de forma controlada en el VPS; quitar el
seeder sólo evita que vuelvan a crearse.
