# Plan para aplicar y encender RK-Demo

Fecha: 2026-11-25
Estado: base técnica inicial implementada —tenant demo, seed sintético, servicio
compose, variables separadas, SOUL demo sin contactos reales y túnel demo
opcional—; pendiente de flujo de aprobación humana, credenciales Meta, Calendar
real y ensayo E2E.

## 1. Decisión de arquitectura

RK-Demo debe usar la **misma plantilla/imagen del agente cliente** y el mismo Core
Bridge, pero como **tenant separado** del tenant productivo de Rockers Kumbia.

```text
Misma plantilla hermes-client-template
Mismo core-api y PostgreSQL
Distinto tenant_id, API key, volumen Hermes, datos, calendario y credenciales
```

Esto permite vender/probar la experiencia real sin convertir la demo en producción
por accidente. La demo debe ser reseteable y no debe contener datos personales ni
números reales de músicos/comitiva.

## 2. Separación de datos ya aplicada en el Core

Las tablas quedan separadas por esquema PostgreSQL según propiedad:

| Esquema | Propiedad | Contenido |
|---|---|---|
| `platform` | Control plane Hermes | tenants, API keys, despliegues, uso/costo agregado |
| `tenant` | Negocio del cliente | catálogos, músicos/comitiva, cotizaciones, apartados, agenda y operaciones |

Esta separación es lógica mientras exista una sola BD compartida. No sustituye el
aislamiento físico futuro por tenant, pero deja explícito qué pertenece a la
plataforma y qué pertenece al negocio.

## 3. Precondiciones antes de una demo comercial

1. Flujo de aprobación humana implementado en el Core:
   - la cotización no se muestra al cliente hasta aprobación de comitiva;
   - el apartado final no se informa hasta confirmación humana;
   - la solicitud captura fecha, horario, ubicación/dirección, ciudad/zona y datos
     del solicitante.
2. Importador de intake funcionando al menos en modo CSV exportado del Google Sheet.
3. Datos demo sintéticos identificables visualmente como demo.
4. Reset de demo documentado y probado.

La demo puede encenderse antes sólo como **demo técnica interna** del pipeline
WhatsApp/MCP/Core, pero no debe presentarse como flujo comercial final porque hoy
`prepare_booking` todavía expone precio/código directamente.

## 4. Implementación del tenant demo

### 4.1 Seed

Implementado en el seed de desarrollo:

- tenant `Rockers Kumbia DEMO`, con GUID fijo distinto del tenant productivo;
- API key propia, derivada de `CLIENT_DEMO_CORE_API_KEY`;
- catálogo sintético con precios ficticios redondos;
- zonas demo;
- músicos/comitiva demo sin teléfonos reales;
- disponibilidad demo controlada.

Los datos productivos se cargan después desde el intake aprobado, no recapturándolos
sobre la demo.

### 4.2 Compose

Implementado como servicio separado:

- `hermes-client-rockers-demo`
- volumen `hermes-client-rockers-demo-data`
- red `client-rockers-demo-net`
- API key `CLIENT_DEMO_CORE_API_KEY`
- prefijo/etiqueta visible `[DEMO]` cuando el canal lo permita
- `CLIENT_SOUL_VARIANT=demo` para usar un SOUL sin teléfonos reales y con el
  flujo comercial objetivo de aprobación humana

No reutilizar el volumen ni la API key del tenant productivo. Las variables de la
demo usan prefijo `WHATSAPP_CLOUD_DEMO_*`, `CLIENT_DEMO_CORE_API_KEY` y
`CLOUDFLARE_DEMO_TUNNEL_TOKEN`; ver `infra/.env.example`.

### 4.3 Canal de demostración

| Opción | Uso recomendado | Observación |
|---|---|---|
| Dashboard web local | pruebas internas | no representa exactamente WhatsApp, pero no depende de Meta |
| WhatsApp Cloud API con número/app de prueba | demo comercial | requiere Meta, webhook y números allowlist |
| WhatsApp productivo | no usar para demo | riesgo de mezclar conversaciones reales |

La demo comercial debería usar número/app de prueba o un ambiente controlado de Meta.
Si se usa dashboard, debe quedar sólo en `127.0.0.1` y con autenticación básica.

## 5. Importador/migrador de intake

### Decisión

El importador debe vivir en el **Core Bridge / control plane**, no dentro del
container de cada cliente.

Razones:

- el agente cliente no debe tener credenciales ni escritura directa a BD;
- el Core puede validar tenant por API key, auditoría, transacciones e idempotencia;
- la importación es una operación administrativa de plataforma, no una capacidad del
  agente conversacional;
- evita duplicar lógica y dependencias en cada container de tenant.

### Ubicación técnica propuesta

```text
core-api-dotnet/
├── Application/Intake/       contratos, DTOs y reglas de importación
├── Infrastructure/Intake/    lectura CSV, validación, diff y persistencia
└── Api o CLI/Intake          punto de entrada operativo
```

Primera versión recomendada: comando interno/CLI del Core, no endpoint público.
Después puede exponerse como tool administrativa para Eve o endpoint protegido.

### Flujo del importador

```text
Google Sheet maestro aprobado
  → exportar pestañas CSV o leer por Google Sheets API
  → validar intake-v2 en modo strict
  → normalizar códigos/importes/booleanos
  → generar diff contra BD
  → operador aprueba
  → importación transaccional e idempotente
  → registrar lote/importación, actor y resultado
```

### Datos que importa

- `01_catalogo_servicios` → `tenant.cat_event_types`
- `02_zonas_recargos` → `tenant.cat_zone_surcharges`
- `03_musicos` → `tenant.cat_musicians`
- `04_politicas_faq` → inicialmente paquete de conocimiento editorial; no inventar
  tabla hasta decidir cómo se versiona/aprueba el conocimiento

### Prioridad

Sí es prioridad, pero con alcance acotado: primero importador CSV/exportación manual,
no integración directa con Google Sheets API. La integración directa a Google Sheets
puede venir después. Este importador elimina capturas manuales, evita duplicados y se
vuelve la puerta única para pasar de demo/intake aprobadas a producción.

No conviene construir una app independiente por cliente ni un importador dentro del
container de Hermes.

## 6. Secuencia recomendada

| Paso | Trabajo | Resultado |
|---|---|---|
| 1 | Esquemas `platform`/`tenant` | separación lógica aplicada en el Core |
| 2 | Importador MVP CSV → Core | carga controlada del intake aprobado |
| 3 | Flujo de aprobación humana | cotización y Calendar cumplen reglas del negocio |
| 4 | Seed/compose RK-Demo separado | demo reseteable sin datos productivos |
| 5 | WhatsApp/Meta ambiente de prueba | experiencia comercial cercana a real |
| 6 | Guion de demo y reset probado | presentación repetible |
| 7 | Intake real aprobado | datos listos para producción |
| 8 | Corte a producción | importación aprobada + Calendar real + WhatsApp real |

## 7. Cómo encender la demo cuando esté implementada

Comandos objetivo, una vez exista el servicio demo:

```bash
cd infra
docker compose -f docker-compose.phase1.yml --env-file .env.local up -d --build postgres-db core-seed core-api
docker compose -f docker-compose.phase1.yml --env-file .env.local --profile client-demo up -d --build hermes-client-rockers-demo
docker compose -f docker-compose.phase1.yml --env-file .env.local ps
docker compose -f docker-compose.phase1.yml --env-file .env.local logs -f hermes-client-rockers-demo
```

Reset objetivo:

```bash
docker compose -f docker-compose.phase1.yml --env-file .env.local stop hermes-client-rockers-demo
docker volume rm hermes-owner-pilot_hermes-client-rockers-demo-data
# resembrar datos demo mediante core-seed/importador demo
docker compose -f docker-compose.phase1.yml --env-file .env.local --profile client-demo up -d hermes-client-rockers-demo
```

El reset no debe borrar `postgres-data` completo ni afectar datos productivos.

## 8. Guion mínimo de demo comercial

1. Cliente pregunta qué servicios ofrece Rockers Kumbia.
2. Cliente pregunta disponibilidad de una fecha y horario.
3. Cliente proporciona ubicación/ciudad y datos de contacto.
4. El agente crea solicitud interna de cotización.
5. Comitiva recibe notificación y aprueba/ajusta/rechaza.
6. Cliente recibe cotización aprobada con folio/código/vigencia.
7. Cliente acepta.
8. Comitiva confirma apartado final.
9. Core crea evento en Calendar con fecha, horario y ubicación.
10. Cliente recibe confirmación final.
11. Eve/dueño plataforma muestra trazabilidad, no captura manual.

## 9. Plan de presentación comercial

### Objetivo

Presentar en 12–15 minutos una experiencia creíble de principio a fin: un cliente
escribe por WhatsApp, solicita cotización, la comitiva la aprueba, el cliente
acepta y el evento queda confirmado en agenda. La presentación debe vender el
flujo de negocio, no sólo mostrar un chatbot.

### Uso del número de prueba

El número personal aportado por el dueño de la plataforma puede usarse como
**número receptor/probador** durante la demo, pero no debe usarse como número
emisor del negocio si también es su WhatsApp personal. El emisor debe ser:

1. preferentemente un número de prueba de Meta para desarrollo; o
2. un número dedicado registrado en WhatsApp Business Platform/Cloud API.

El número receptor se configura sólo en Meta y/o `WHATSAPP_CLOUD_ALLOWED_USERS`
dentro de `.env.local`; no se comitea en el repositorio ni se incrusta en plantillas.

### Roles de la presentación

| Rol | Quién | Función |
|---|---|---|
| Presentador | Gustavo/Eve | narra el valor de negocio y controla la computadora |
| Cliente | número receptor de prueba | escribe desde WhatsApp como promotor interesado |
| Comitiva | segunda persona o el mismo presentador | aprueba/ajusta/rechaza desde el canal operativo |
| Sistema | RK-Demo | conversa, valida, calcula, registra y agenda |

Si no hay segunda persona, el presentador puede alternar entre el teléfono y la
vista de comitiva, pero es menos elegante. Lo ideal es tener dos personas o dos
dispositivos.

### Preparación técnica mínima

1. Implementar el flujo mínimo de aprobación humana en Core:
   solicitud → aprobación comitiva → cotización visible → aceptación cliente →
   confirmación final → evento Calendar.
2. Crear tenant `rockers-demo` separado, con seed sintético y API key separada.
3. Configurar Meta/WhatsApp Cloud API en ambiente de prueba:
   app, WABA, número emisor de prueba o dedicado, token, verify token y webhook.
4. Exponer webhook con Cloudflare Tunnel y validar firma/recepción.
5. Agregar el número receptor como probador/allowlist en configuración local.
6. Probar reset de demo dos veces antes de presentar.
7. Preparar una fecha demo libre y una fecha demo ocupada.
8. Tener respaldo grabado o capturas por si Meta/WhatsApp falla en vivo.

### Guion sugerido de 12–15 minutos

| Tiempo | Escena | Qué se muestra |
|---|---|---|
| 0:00–1:00 | Contexto | “Un promotor encuentra a Rockers Kumbia y escribe por WhatsApp.” |
| 1:00–2:30 | Catálogo | Cliente pregunta servicios; bot responde sin inventar precios cerrados |
| 2:30–4:30 | Disponibilidad | Cliente da fecha/hora/ubicación; bot consulta y detecta datos faltantes |
| 4:30–5:30 | Solicitud interna | Bot confirma que enviará la solicitud a comitiva; no muestra cotización directa |
| 5:30–7:00 | Aprobación humana | Comitiva ve solicitud, aprueba o ajusta; se evidencia control humano |
| 7:00–8:30 | Cotización al cliente | Cliente recibe folio/código/vigencia sólo después de aprobación |
| 8:30–9:30 | Aceptación cliente | Cliente responde folio+código; sistema registra aceptación idempotente |
| 9:30–11:00 | Confirmación final | Comitiva confirma; Core crea evento Calendar con fecha/hora/ubicación |
| 11:00–12:00 | Confirmación cliente | Cliente recibe mensaje final de apartado confirmado |
| 12:00–15:00 | Valor plataforma | Eve muestra trazabilidad, control multi-tenant y visión de escalamiento |

### Mensajes clave para vender

- No es sólo un chatbot: es una operación comercial con control humano.
- El cliente final no necesita instalarse nada ni entender claves/IDs.
- La banda no pierde control de precios ni agenda.
- El sistema evita capturas manuales repetidas y deja trazabilidad.
- La misma arquitectura puede replicarse a otros clientes/giros como tenants.

### Qué evitar durante la presentación

- No mostrar API keys, tokens ni `.env.local`.
- No usar teléfonos reales de músicos/comitiva en datos demo.
- No editar BD manualmente en vivo; rompe la narrativa de automatización.
- No prometer que la demo ya es producción; presentarla como piloto controlado.
- No usar el WhatsApp personal del presentador como emisor del negocio.

### Plan B si WhatsApp/Meta falla

1. Mostrar la conversación en una simulación controlada o dashboard local.
2. Usar video/capturas de una corrida real previa.
3. Explicar el webhook y mostrar que la lógica Core/approval sí funciona.
4. Dejar la prueba de WhatsApp real como follow-up inmediato, no bloquear la venta.

## 10. Criterios de aceptación de RK-Demo

- [x] Tenant demo separado, con API key separada.
- [x] Sin teléfonos reales ni datos sensibles.
- [ ] Reset probado al menos dos veces.
- [ ] Cotización nunca visible al cliente antes de aprobación.
- [ ] Evento Calendar nunca creado antes de confirmación humana.
- [ ] Importación reproducible desde el intake aprobado.
- [ ] Logs/auditoría permiten reconstruir quién aprobó qué.
- [ ] Se puede repetir el guion completo sin intervención manual en BD.

## 11. Diseño del slice mínimo de aprobación humana

El slice mínimo debe implementarse como un flujo vertical completo pero pequeño,
sin esperar a que exista toda la Fase 3.

### Modelo y estados

1. Extender la solicitud de apartado/cotización con:
   - `event_start_at` / `event_end_at` (`TIMESTAMPTZ`);
   - `venue_name` y/o `venue_address`;
   - `city`, `zone_code`;
   - datos del solicitante;
   - estado de revisión, monto aprobado, notas de decisión, actor y fecha de aprobación.
2. Estado mínimo recomendado:

```text
draft
→ pending_owner_review
→ quote_approved | quote_rejected
→ client_accepted
→ pending_calendar_confirmation
→ calendar_confirmed | calendar_rejected
```

3. La vigencia de la cotización debe iniciar cuando la comitiva aprueba, no cuando
   el cliente hace la solicitud.
4. Repetir aprobación/aceptación/confirmación debe ser idempotente: mismo folio,
   sin duplicar eventos ni operaciones.

### Roles y herramientas

Agregar rol `TenantAdmin` separado de `TenantAgent`:

| Rol | Uso | Herramientas |
|---|---|---|
| `TenantAgent` | cliente público | catálogo, disponibilidad, enviar solicitud, aceptar cotización aprobada |
| `TenantAdmin` | comitiva/negocio | ver pendientes, aprobar, ajustar, rechazar, confirmar Calendar |
| `OwnerAdmin` | plataforma/Eve | reportes, operación, auditoría y soporte |

Tools mínimas públicas:

- `submit_booking_request` — crea solicitud interna; no devuelve precio/código
  visible al cliente.
- `get_booking_status` — consulta folio sin exponer datos internos excesivos.
- `accept_approved_quote` — cliente acepta folio+código después de aprobación.

Tools mínimas de comitiva:

- `get_pending_quote_requests`
- `approve_quote_request`
- `adjust_quote_request`
- `reject_quote_request`
- `get_pending_calendar_confirmations`
- `confirm_calendar_event`
- `reject_calendar_event`

Para el slice no hace falta construir todavía una PWA. La comitiva puede operar
por un agente/canal interno o una pantalla web sencilla; lo importante es que la
mutación pase por Core con rol, auditoría e idempotencia.

### Notificaciones

Primera versión: bandeja/cola de pendientes consultable por la comitiva. Las
notificaciones proactivas por WhatsApp no deben depender de mensajes libres fuera
de la ventana de 24 h; si se usan, requerirán plantillas aprobadas. Para la demo
se puede operar con una vista de pendientes y notificación manual/controlada.

### Calendar real

Definir en Core una abstracción pequeña tipo `ICalendarEventWriter`:

```text
confirm_calendar_event
  → validar estado pending_calendar_confirmation
  → crear evento Google Calendar con fecha/hora/ubicación
  → guardar calendar_event_id, enlace y resultado
  → marcar calendar_confirmed
```

La integración real debe vivir en Infrastructure del Core. Las credenciales de
Google se configuran en el servidor/Core, nunca en el contenedor del agente ni en
el LLM. Para un calendario de grupo conviene evaluar service account con acceso
compartido al calendario o OAuth instalado/refresh token; la elección depende del
tipo de cuenta Google y de cómo se haya creado el proyecto en Cloud Console.

### Compatibilidad incremental

Para no romper todo de golpe, el flujo nuevo puede implementarse con tools nuevas
y mantener temporalmente `prepare_booking`/`confirm_booking` como implementación
técnica anterior. Cuando el slice esté verificado, el agente RK-Demo debe usar
sólo las tools nuevas; las viejas se retiran o quedan restringidas fuera del
agente público.
