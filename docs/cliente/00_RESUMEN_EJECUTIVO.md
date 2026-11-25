# Resumen ejecutivo — Piloto Hermes para Rockers Kumbia

## Qué es

Hermes será un asistente oficial de contratación de Rockers Kumbia en WhatsApp.
Su objetivo es responder rápido, ordenar la información del cliente y generar una
solicitud de apartado que la comitiva pueda cerrar manualmente.

## Qué hará el asistente

- Presentar a Rockers Kumbia y explicar sus servicios.
- Mostrar tipos de presentación, duración y tarifa base aprobada.
- Consultar disponibilidad de fechas y horarios usando la agenda autorizada.
- Preparar una cotización estimada y enviarla primero a revisión del
  propietario/comitiva autorizada.
- Mostrar la cotización al cliente **sólo después de aprobada**.
- Cuando el cliente acepte, esperar confirmación del propietario antes de crear
  el evento en Google Calendar con fecha, hora y ubicación.
- Informar al cliente cuando el apartado haya sido confirmado en Calendar.
- Derivar a una persona autorizada cuando el cliente pida negociar, cancelar,
  cambiar condiciones o resolver algo fuera del alcance del asistente.

## Qué no hará

- No inventará precios ni disponibilidad.
- No cerrará un precio final ni negociará descuentos.
- No cobrará ni pedirá anticipos.
- No cancelará ni moverá eventos por sí mismo.
- No compartirá teléfonos internos ni datos no autorizados.
- No reemplazará la confirmación humana final de la agrupación.

## Información necesaria para empezar

| Información | Cómo se captura |
|---|---|
| Servicios, tarifas base y duración | Google Sheet maestro |
| Zonas y recargos | Google Sheet maestro |
| Comitiva y contactos autorizados | Google Sheet maestro |
| Políticas, preguntas frecuentes y tono | Google Sheet maestro |
| Agenda real del grupo | Google Calendar del grupo |
| Canal oficial de atención | WhatsApp Business / Meta |

## Regla principal de trabajo

Se usará **un solo Google Sheet maestro** para los datos del piloto. No se
trabajará con archivos duplicados, copias por WhatsApp o versiones sueltas de
Excel/CSV. Las correcciones se hacen dentro del mismo archivo para conservar
historial y evitar información desactualizada.

La agenda no se llenará en hojas de cálculo: saldrá del **Google Calendar del
grupo**.

## Resultado esperado del piloto

Al final del piloto, un promotor debería poder escribir por WhatsApp, conocer los
servicios, revisar disponibilidad y recibir una cotización ya aprobada por la
comitiva. Si la acepta, la comitiva autoriza la creación del evento en Google
Calendar y el cliente recibe confirmación. La comitiva conserva control humano
sobre precio, negociación, contrato, anticipo y logística final.
