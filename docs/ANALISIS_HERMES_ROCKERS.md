# Análisis — dónde Hermes aporta valor a Rockers Kumbia

> Alcance definido del MVP piloto y roadmap de mejoras. Varios ítems del roadmap
> los puede ejecutar el agente dueño (Eve) con las herramientas del Core.

## 1. Mapa de valor identificado

| Actividad de la banda | Qué aporta Hermes | Cuándo |
|---|---|---|
| **Contratación** (hoy: WhatsApp personal de 4 contactos, respuestas tardías, cotizaciones a mano) | Bot 24/7 que cotiza con tarifas oficiales, verifica fecha y registra solicitud con folio. Nadie pierde un cliente por no contestar. | **MVP** |
| **Agenda compartida** (4 autorizados sin vista única) | Una sola fuente de verdad de fechas ocupadas; el bot no ofrece fechas tomadas. | **MVP** (lectura) / Fase 3 (escritura por comitiva) |
| **Filtrado de clientes** | Preguntas frecuentes resueltas por FAQ; sólo llegan a la comitiva los casos que sí necesitan humano (negociar, contratos). | **MVP** |
| **Fans / difusión** | Responder dónde escucharlos, próximos eventos públicos, enlaces de redes. | Fase 3 |
| **Coordinación interna** | Recordatorios de logística a músicos, lista de rol por evento, aviso de cambios. | Fase 3+ |
| **Operación del negocio** (Eve) | Reportes de solicitudes por día/semana, funnel cotización→apartado→gestionado, consumo/costo del agente por cliente. | **MVP** (básico) / mejoras continuas |
| **Contenido para redes** | Borradores de flyers/anuncios con datos del evento. | Fase 4 (toolset de imagen/archivos, hoy deshabilitado) |
| **Post-evento** | Seguimiento: confirmar asistencia, agradecimiento, pedir reseña. | Fase 4 |

## 2. WhatsApp — decisión de arquitectura

El cliente real opera por WhatsApp. **Decisión actual: usar WhatsApp Cloud API
oficial desde el piloto** y descartar Baileys/QR como camino de producto.

| Aspecto | Cloud API oficial |
|---|---|
| Riesgo de cuenta | Sin riesgo de bloqueo por cliente no oficial; depende de cumplir políticas de Meta. |
| Requisitos | Cuenta Meta Business, app de Meta, número dedicado, token permanente, verificación de webhook y webhook HTTPS público. |
| Costo de conversación | Las respuestas dentro de la ventana de 24 h son mensajes `service`: los primeros 1,000 entregados/mes por número son gratuitos; después la tarifa México publicada es aprox. **$0.1565 MXN/mensaje**. Plantillas `utility` aprox. **$0.1565 MXN** y `marketing` aprox. **$0.7298 MXN**, antes de impuestos. |
| Limitación clave | Fuera de la ventana de 24 h iniciada por el cliente sólo se pueden enviar plantillas aprobadas. El MVP responde conversaciones entrantes, así que normalmente no necesita plantillas. |

El webhook del contenedor se mantiene privado/loopback; la entrada pública se
hace mediante Cloudflare Tunnel o un proxy HTTPS controlado. La política de
admisión inicial es lista blanca (`WHATSAPP_CLOUD_DM_POLICY=allowlist` con
`WHATSAPP_CLOUD_ALLOWED_USERS`); abrir el bot al público exige confirmar ambas
(`WHATSAPP_CLOUD_DM_POLICY=open` y `WHATSAPP_CLOUD_ALLOW_ALL_USERS=true`)
porque cualquier número de WhatsApp podría escribirle.

## 3. Alcance concreto del MVP (capacidades del agente cliente)

**Sí puede:**

- Presentarse como asistente de Rockers Kumbia y describir el proyecto musical.
- Listar servicios con tarifa base (`get_services`).
- Decir quiénes integran/comandan la banda (`get_musicians`) — sin dar teléfonos
  de músicos, sólo comitiva autorizada.
- Consultar si una fecha está libre (`check_availability`).
- Preparar solicitudes de cotización con datos completos del evento
  (`prepare_booking` como base técnica).
- Mostrar cotización al cliente únicamente después de aprobación del
  propietario/comitiva.
- Registrar la aceptación del cliente con folio + código de forma idempotente;
  el apartado final requiere confirmación humana y creación del evento en Calendar.
- Derivar a la comitiva autorizada los temas fuera de alcance.
- Contestar FAQs que vengan del intake (`04_politicas_faq.csv`).

**No puede (y no debe):**

- Negociar, dar descuentos ni cerrar precio final (la cotización es estimada).
- Cobrar, pedir anticipos ni registrar pagos.
- Cancelar, mover ni modificar apartados existentes.
- Confirmar disponibilidad sin consultar la herramienta.
- Inventar fechas de presentaciones futuras.
- Compartir teléfonos de músicos ni datos internos.
- Ejecutar comandos, navegar, tocar archivos ni cambiar configuración.

## 4. Próximas mejoras (roadmap)

> Nota 28-nov-2026: este roadmap es histórico (varios ítems ya se implementaron:
> 2, 3, 4 en parte y 6). El backlog vivo de mejoras se mantiene en `MEJORAS.md`.

| # | Mejora | Quién la hace | Notas |
|---|---|---|---|
| 1 | **Importador MVP de intake** — CSV exportados del Sheet maestro → seed transaccional/idempotente en Core | Devin/Core | Prioridad alta y acotada; vive en Core/control plane, no en containers cliente; ver `PLAN_RK_DEMO.md` |
| 2 | **Flujo de aprobación humana** — cotización primero al propietario/comitiva y evento Calendar sólo tras confirmación | Core + Eve/comitiva | Cambia prepare→confirm actual: precio/código no se muestran al cliente hasta aprobación; requiere acciones auditables |
| 3 | **RK-Demo separado y reseteable** | Devin/Core + infra | Misma plantilla del cliente, tenant/API key/volumen/credenciales separadas; ver `PLAN_RK_DEMO.md` |
| 4 | **WhatsApp Cloud API** en `hermes-client-rockers` | Devin (config) + dueño (Meta Business, número dedicado, túnel HTTPS) | Integración implementada; falta alta en Meta y prueba E2E |
| 5 | **Google Calendar** como fuente de disponibilidad y creación de eventos | Devin/Core + dueño/cuenta Google | Requiere migrar de fecha-only a ventanas fecha+hora con ubicación; primero lectura, después escritura controlada |
| 6 | **Estado de apartado** — consultar estatus de un folio | Fase 3 Core: `get_booking_status` | Lectura de solicitudes/estados por folio |
| 7 | **Tools administrativas/reportes para Eve** — funnel, eventos por tipo, gestión de solicitudes | Eve/Core | `get_tenant_bookings`, `get_funnel`, cambios de estado auditables |
| 8 | **Recordatorios a músicos** (cron → WhatsApp internos) | Fase 4: `cronjob` toolset + tabla de logística | Toolset hoy deshabilitado |
| 9 | **Cancelación por promotor** con código | Fase 4: `cancel_booking` + política de cancelaciones del intake | Requiere política de la banda |
| 10 | **Anticipo/registro de pago** | Fase 4+: link de pago o marca `anticipo_recibido` | Fuera del piloto |
| 11 | **PWA móvil operativa** — notificaciones, aprobaciones, presupuestos y folios | Fase 4/5 | No es prioridad inmediata, pero sí la capa de experiencia futura antes que una app nativa |
| 12 | **Dashboard del tenant** — la banda ve sus solicitudes | Fase 5: portal o `hermes dashboard` por cliente | Diseño multi-tenant |
| 13 | **Multi-red** — Instagram/Facebook DM, web widget | Fase 5+ | Otras plataformas Hermes |

## 5. Lo que Eve (agente dueño) podría operar mañana

Si se le dan tools de administración (Fase 3), Eve puede ejecutar varias
mejoras sin tocar código: registrar fechas bloqueadas por la banda, marcar
solicitudes como gestionadas, consultar el funnel por tenant y ajustar cuotas.
Diseñarlo así convierte al dueño en el operador diario de la plataforma sin
abrir DBeaver.
