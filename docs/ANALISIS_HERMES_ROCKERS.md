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

El cliente real opera por WhatsApp. Hermes soporta dos caminos:

| Opción | Qué es | Pros | Contras | Cuándo |
|---|---|---|---|---|
| **Baileys bridge** | Emula WhatsApp Web con un número dedicado del bot. | Cero trámite, funciona hoy, mismo contenedor. | No oficial: riesgo de restricción de cuenta; usar **número dedicado** (no personal), sin envío masivo. | **Piloto** |
| **Cloud API (Meta oficial)** | API oficial de WhatsApp Business. | Sin riesgo de ban, plantillas aprobadas, estable. | Requiere cuenta Meta Business, verificación y **webhook público** — hoy el stack no expone nada a Internet. | **Producción** |

**Recomendación:** piloto en Baileys con número dedicado de la banda; migración
a Cloud API cuando el piloto demuestre valor (entonces sí se diseña la entrada
pública con proxy/túnel). Telegram del cliente ya quedó como superficie de
desarrollo interno — WhatsApp es la superficie de producto.

Nota de seguridad: en WhatsApp llegan mensajes de cualquier número — el
`allowed_users` de Telegram no aplica igual; hay que definir política de
admisión (aceptar todo entrante vs lista blanca de promotores conocidos).

## 3. Alcance concreto del MVP (capacidades del agente cliente)

**Sí puede:**

- Presentarse como asistente de Rockers Kumbia y describir el proyecto musical.
- Listar servicios con tarifa base (`get_services`).
- Decir quiénes integran/comandan la banda (`get_musicians`) — sin dar teléfonos
  de músicos, sólo comitiva autorizada.
- Consultar si una fecha está libre (`check_availability`).
- Generar cotización con desglose, folio, código y vigencia de 30 min
  (`prepare_booking`).
- Confirmar el apartado con folio + código, idempotente (`confirm_booking`).
- Derivar a la comitiva autorizada los temas fuera de alcance.
- Contestar FAQs que vengan del intake (`06_politicas_faq.md`).

**No puede (y no debe):**

- Negociar, dar descuentos ni cerrar precio final (la cotización es estimada).
- Cobrar, pedir anticipos ni registrar pagos.
- Cancelar, mover ni modificar apartados existentes.
- Confirmar disponibilidad sin consultar la herramienta.
- Inventar fechas de presentaciones futuras.
- Compartir teléfonos de músicos ni datos internos.
- Ejecutar comandos, navegar, tocar archivos ni cambiar configuración.

## 4. Próximas mejoras (roadmap)

| # | Mejora | Quién la hace | Notas |
|---|---|---|---|
| 1 | **WhatsApp Baileys** en `hermes-client-rockers` | Devin (config) + dueño (SIM dedicado + pairing QR) | Requiere `whatsapp` platform en el config del cliente |
| 2 | **FAQs en SOUL/memoria** desde `06_politicas_faq.md` devuelto | Dueño (copiar texto) o Eve con tool de edición de SOUL | Eve podría editar SOUL del cliente vía nueva tool `update_client_soul` (Fase 3) |
| 3 | **Agenda con escritura** — que la comitiva bloquee fechas por chat | Fase 3 Core: `block_date`/`release_date` con rol `tenant_admin` | Requiere distinguir comitiva del público en el allowlist |
| 4 | **Estado de apartado** — consultar estatus de un folio | Fase 3 Core: `get_booking_status` | Fácil: lectura de `info_event_requests` por folio |
| 5 | **Anticipo/registro de pago** | Fase 4: integrar link de pago o marca `anticipo_recibido` | Fuera del piloto |
| 6 | **Reportes del cliente para Eve** — funnel, eventos por tipo | Eve: nuevas tools `get_tenant_bookings`, `get_funnel` | Sólo lectura, agregadas |
| 7 | **Recordatorios a músicos** (cron → WhatsApp internos) | Fase 4: `cronjob` toolset + tabla de logística | Toolset hoy deshabilitado |
| 8 | **Cancelación por promotor** con código | Fase 4: `cancel_booking` + política del intake §2 | Requiere política de la banda |
| 9 | **Multi-red** — Instagram/Facebook DM, web widget | Fase 5 | Otras plataformas Hermes |
| 10 | **Dashboard del tenant** — la banda ve sus solicitudes | Fase 5: portal o `hermes dashboard` por cliente | Diseño multi-tenant |

## 5. Lo que Eve (agente dueño) podría operar mañana

Si se le dan tools de administración (Fase 3), Eve puede ejecutar varias
mejoras sin tocar código: registrar fechas bloqueadas por la banda, marcar
solicitudes como gestionadas, consultar el funnel por tenant y ajustar cuotas.
Diseñarlo así convierte al dueño en el operador diario de la plataforma sin
abrir DBeaver.
