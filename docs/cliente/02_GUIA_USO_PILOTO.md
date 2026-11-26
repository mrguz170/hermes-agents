# Guía de uso del piloto — Rockers Kumbia

## Antes de empezar

El piloto opera cuando existen estas cinco cosas:

1. Google Sheet maestro completo y en estado `aprobado`.
2. Google Calendar del grupo definido y con los eventos reales registrados.
3. WhatsApp Business/Meta configurado por el equipo técnico.
4. Integrantes de la comitiva designados para aprobaciones y escalaciones.
5. Datos importados y validados por el equipo técnico.

## Experiencia del cliente (promotor)

1. Escribe al número oficial de WhatsApp de Rockers Kumbia.
2. Pregunta por servicios, precios aproximados o disponibilidad.
3. El asistente responde sólo con información aprobada por la agrupación.
4. Si hay intención real de contratar, el asistente le pide en conversación:
   - tipo de evento,
   - fecha,
   - horario de inicio y fin,
   - sede/lugar y ciudad,
   - aforo estimado (para cuántas personas es el evento),
   - pin de ubicación si puede compartirlo (ubicación exacta del evento),
   - su nombre y un medio de contacto.
5. El asistente confirma el resumen y le avisa que la cotización pasará a
   revisión de la comitiva — **el cliente aún no recibe precio**.
6. Cuando la comitiva aprueba, el cliente recibe la cotización como **documento PDF con la marca de la agrupación**, que incluye:
   - monto estimado total y desglose,
   - datos completos de su evento,
   - folio,
   - código de aceptación,
   - vigencia de la cotización.
7. Si el cliente prefiere hablar por voz, la comitiva puede llamarlo — el cliente ya tiene la cotización en mano y la llamada sirve para cerrar el trato, no para empezarlo.
8. Si el cliente decide contratar, responde aceptando con su folio y código.
9. La comitiva da la confirmación final y el evento se crea automáticamente en
   el Google Calendar del grupo con fecha, horario, ubicación y pin exacto en el mapa.
10. El cliente recibe el aviso de fecha confirmada.
11. Si el cliente pide negociar, cambiar fecha, cancelar o algo fuera de lo
    anterior, el asistente lo deriva con un contacto autorizado de la comitiva.

## Tareas de la comitiva durante el piloto

### Aprobaciones (lo más importante)

La comitiva gestiona todo **desde su propio WhatsApp**, en el canal interno autorizado — no necesita abrir ninguna aplicación ni panel adicional. Cuando llega una solicitud nueva, los integrantes autorizados reciben un mensaje con el resumen (tipo de evento, fecha, horario, sede, zona, aforo y monto estimado) y responden en lenguaje natural, por ejemplo: "apruébalo", "apruébalo pero súbele a 42,000" o "recházalo, esa fecha no podemos".

Las decisiones disponibles son:

| Acción | Efecto |
|---|---|
| **Aprobar** | El cliente recibe la cotización con folio, código y vigencia |
| **Aprobar con ajuste** | Igual, pero con el monto modificado por la comitiva |
| **Rechazar** | El cliente no recibe cotización; el asistente informa cortésmente |

Después de que el cliente acepta, la comitiva da una **segunda decisión**:

| Acción | Efecto |
|---|---|
| **Confirmar evento** | Se crea el evento en Google Calendar automáticamente |
| **No confirmar** | El apartado no se agenda; se atiende manualmente |

### Operación diaria

| Necesidad | Dónde se actualiza |
|---|---|
| Cambiar tarifa base o descripción de un servicio | Google Sheet maestro |
| Agregar o quitar zona de cobertura | Google Sheet maestro |
| Cambiar contacto autorizado | Google Sheet maestro |
| Actualizar políticas o respuestas frecuentes | Google Sheet maestro |
| Registrar un evento cerrado por fuera del asistente | Google Calendar del grupo |
| Atender negociaciones, contratos y anticipos | Directamente la comitiva |

### Qué debe revisar la comitiva periódicamente

- Que las solicitudes estén llegando a revisión (no directo al cliente).
- Que los montos aprobados tengan sentido.
- Que las fechas reales estén ocupadas en Google Calendar.
- Que las respuestas del asistente coincidan con las políticas aprobadas.
- Que las escalaciones lleguen al contacto correcto.

## Qué reportar como problema al equipo técnico

Reporten con captura de pantalla y hora aproximada cuando el asistente:

- invente un precio o una fecha;
- muestre una cotización sin que la comitiva la haya aprobado;
- no entienda una pregunta frecuente ya capturada;
- comparta un dato que no debía compartir;
- no genere folio cuando debería;
- no derive correctamente a una persona autorizada;
- diga que una fecha está libre cuando el calendario la tiene ocupada;
- confirme o agende algo sin la autorización de la comitiva.

## Límites del piloto (importantes)

- Toda cotización es **estimada** hasta que la comitiva la apruebe.
- El cliente **nunca** ve una cotización sin aprobación humana.
- El evento en Calendar **nunca** se crea sin confirmación humana.
- El asistente no cobra, no confirma anticipos ni maneja dinero.
- El asistente no cancela ni mueve eventos.
- El asistente no negocia descuentos ni condiciones especiales.
- Precio final, contrato, anticipo y logística siempre los cierra una persona
  autorizada de la comitiva.
- El asistente responde en WhatsApp dentro de la ventana de atención de la
  conversación; las notificaciones fuera de plazo pueden requerir plantillas
  oficiales de Meta.

## Preguntas frecuentes de operación

**¿Qué pasa si la comitiva tarda en aprobar?**
El cliente queda informado de que su solicitud está en revisión. El tiempo de
respuesta de la comitiva es parte de la experiencia: conviene definir un
compromiso interno (por ejemplo, mismo día hábil).

**¿La cotización aprobada puede expirar?**
Sí. Toda cotización tiene vigencia. Si expira, el cliente puede pedir una nueva
revisión.

**¿Dos clientes pueden pedir la misma fecha?**
Sí, y por eso existe la confirmación humana final: la comitiva decide cuál se
agenda. El calendario del grupo es la fuente de verdad de la disponibilidad.

**¿El asistente reemplaza a quien contesta hoy el WhatsApp?**
No. Le quita el trabajo repetitivo (informar precios, servicios, disponibilidad
y ordenar solicitudes), pero las decisiones y los casos especiales los sigue
atendiendo la comitiva.
