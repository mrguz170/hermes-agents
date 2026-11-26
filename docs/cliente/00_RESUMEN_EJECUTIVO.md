# Resumen ejecutivo — Piloto Hermes para Rockers Kumbia

## Qué es

Hermes es el asistente oficial de contratación de Rockers Kumbia en WhatsApp.
Atiende promotores y clientes potenciales con la información aprobada por la
agrupación, ordena las solicitudes y ejecuta el flujo de cotización y apartado
**siempre bajo control humano de la comitiva**.

La regla central: **el asistente informa y gestiona, pero la comitiva decide.**
Ninguna cotización llega al cliente sin aprobación humana y ningún evento se
agenda sin confirmación humana.

## Funciones del asistente (alcance definido)

### Lo que el asistente SÍ hace

| # | Función | Detalle |
|---|---|---|
| 1 | Presentar a la agrupación | Explica servicios, tipos de show, duración y qué incluye cada uno |
| 2 | Responder preguntas frecuentes | Sólo con las respuestas oficiales aprobadas por la banda en el intake |
| 3 | Informar tarifas base | Precios base aprobados por tipo de evento y recargos por zona |
| 4 | Consultar disponibilidad | Revisa si una fecha está ocupada antes de levantar una solicitud |
| 5 | Levantar solicitud de cotización | Captura tipo de evento, fecha, horario, sede, ciudad, aforo estimado, pin de ubicación y datos del solicitante |
| 6 | Entregar cotización aprobada en PDF | Documento profesional con la marca de la agrupación (logo y colores), monto, folio, código de aceptación y vigencia — **sólo después de que la comitiva la aprueba** |
| 7 | Registrar la aceptación del cliente | Folio + código; pasa el apartado a confirmación final de la comitiva |
| 8 | Agendar en Google Calendar | Al confirmarse la comitiva, crea el evento con fecha, horario, ubicación y pin exacto en el mapa |
| 9 | Informar estado de una solicitud | El cliente puede consultar su folio en cualquier momento |
| 10 | Facilitar la llamada de cierre | Cuando el cliente lo prefiere, la comitiva lo llama cuando el cliente ya tiene la cotización en mano — el trato se cierra por voz con contexto completo |
| 11 | Derivar a una persona autorizada | Negociaciones, cancelaciones, cambios de fecha, contratos y todo lo fuera de alcance |

### Lo que el asistente NO hace (límites estrictos)

| # | Límite | Razón |
|---|---|---|
| 1 | No muestra cotizaciones sin aprobar | El cliente nunca ve un precio que la comitiva no haya validado |
| 2 | No negocia ni da descuentos | Toda negociación se deriva a la comitiva |
| 3 | No cierra precio final | Toda cotización es estimada hasta aprobación humana |
| 4 | No agenda sin confirmación humana | El evento en Calendar requiere autorización expresa |
| 5 | No cobra ni gestiona anticipos | No maneja dinero; eso siempre es gestión de la comitiva |
| 6 | No cancela ni mueve eventos | Esos cambios los atiende una persona autorizada |
| 7 | No inventa precios ni disponibilidad | Si no tiene el dato aprobado, lo escala o lo aclara |
| 8 | No comparte datos internos | Teléfonos de músicos no autorizados jamás se exponen |

## Flujo completo de una contratación

```text
Cliente escribe por WhatsApp
  → el asistente informa servicios y disponibilidad
  → el cliente decide y da sus datos del evento
  → la comitiva recibe la solicitud EN SU PROPIO WHATSAPP y la APRUEBA / AJUSTA / RECHAZA
  → sólo si fue aprobada, el cliente recibe la cotización en PDF (con la marca del grupo) + folio + código
  → si el cliente lo prefiere, la comitiva lo llama para cerrar el trato — ya con la cotización en mano
  → el cliente acepta con folio y código
  → la comitiva da la CONFIRMACIÓN FINAL
  → el evento se crea en Google Calendar automáticamente con pin de ubicación
  → el cliente recibe la confirmación de su fecha
```

La comitiva conserva en todo momento el control sobre precio, negociación,
contrato, anticipo y logística.

## Roles en el piloto

| Rol | Quién | Qué hace |
|---|---|---|
| Cliente / promotor | Cualquier persona que escribe al WhatsApp | Pregunta, solicita, acepta cotizaciones |
| Comitiva autorizada | Integrantes designados de Rockers Kumbia | Aprueban cotizaciones, confirman eventos, atienden escalaciones |
| Equipo técnico | Implementación Hermes | Configura, valida datos, mantiene el sistema |

## Información necesaria para arrancar

| Información | Fuente | Quién la proporciona |
|---|---|---|
| Servicios, tarifas base y duración | Google Sheet maestro | Comitiva |
| Zonas de cobertura y recargos | Google Sheet maestro | Comitiva |
| Contactos autorizados de la comitiva | Google Sheet maestro | Comitiva |
| Políticas, FAQs y tono del asistente | Google Sheet maestro | Comitiva |
| Agenda real del grupo | Google Calendar en la cuenta de Google DEL GRUPO (no del equipo técnico) | Comitiva |
| Canal oficial de WhatsApp | Meta Business | Equipo técnico + comitiva |
| Logo en alta resolución y colores de marca | Archivos de diseño de la agrupación | Comitiva |
| Números de WhatsApp de los integrantes autorizados | Definición interna | Comitiva |

## Regla principal de datos

**Un solo Google Sheet maestro.** No se trabaja con archivos duplicados, copias
por WhatsApp ni versiones sueltas de Excel. Las correcciones se hacen dentro del
mismo archivo conservando historial. La agenda no se captura en hojas: sale del
Google Calendar del grupo.

## Resultado esperado del piloto

Al final del piloto, un promotor podrá escribir por WhatsApp, conocer los
servicios, revisar disponibilidad y recibir una cotización aprobada por la
comitiva en minutos u horas — no en días de idas y vueltas. Al aceptarla y
confirmarse, la fecha queda agendada en el calendario oficial del grupo sin
captura manual duplicada. La comitiva reduce trabajo repetitivo de mensajes y
conserva el control total de las decisiones de negocio.
