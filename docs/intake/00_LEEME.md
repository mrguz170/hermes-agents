# Paquete de intake — Rockers Kumbia

Versión del esquema: **intake-v2**

Propósito: capturar los datos oficiales que alimentarán el asistente de
contratación. Nada se publica sin que la agrupación revise y confirme el paquete.

Documentos cliente-facing relacionados:

- `docs/cliente/00_RESUMEN_EJECUTIVO.md`
- `docs/cliente/01_GUIA_COMPARTIR_INTAKE.md`
- `docs/cliente/02_GUIA_USO_PILOTO.md`

## Principio de trabajo

La fuente operativa será **un solo Google Sheet maestro** compartido en Drive.
No se editan CSV sueltos ni se crean copias tipo `final_v2`, `final_corregido`
o archivos duplicados por WhatsApp.

Los CSV de esta carpeta son **plantillas técnicas de esquema** para crear esa
hoja y para validar exportaciones. No son la copia de trabajo del cliente.

El archivo bootstrap para crear el Google Sheet se genera desde el repo:

```bash
python tools/build_intake_xlsx.py
# produce docs/cliente/RK-Intake-maestro-BOOTSTRAP.xlsx
```

Ese `.xlsx` se sube a Drive una sola vez, se convierte a Google Sheet nativo y
deja de editarse como Excel.

## Fuente de verdad por tema

| Tema | Fuente de verdad |
|---|---|
| Catálogo de servicios | Google Sheet maestro |
| Zonas y recargos | Google Sheet maestro |
| Músicos, comitiva y contactos autorizados | Google Sheet maestro |
| Políticas, FAQs y tono | Google Sheet maestro |
| Agenda y disponibilidad | **Google Calendar del grupo** — no se captura en el intake |
| Folios y apartados confirmados | Base de datos del Core |

## Estructura del Google Sheet maestro

Crear un solo archivo llamado, por ejemplo, `RK - Intake maestro - Piloto Hermes`
con estas pestañas:

| Pestaña | Uso |
|---|---|
| `00_INICIO` | Estado del paquete, responsable, fecha de revisión y notas. |
| `01_catalogo_servicios` | Servicios ofrecibles, tarifa base y duración. |
| `02_zonas_recargos` | Zonas válidas y recargo por logística/traslado. |
| `03_musicos` | Integrantes/comitiva y contactos autorizados. |
| `04_politicas_faq` | Políticas y respuestas oficiales a preguntas frecuentes. |

En `00_INICIO` se recomienda capturar:

- `estado_paquete`: `borrador`, `en_revision` o `aprobado`.
- `responsable_banda`: nombre de quien confirma los datos.
- `fecha_ultima_revision`: `aaaa-mm-dd`.
- `notas`: decisiones o pendientes.

## Por qué existen columnas `codigo`

`codigo` es una llave técnica estable, no un dato público. Sirve para que el
sistema sepa exactamente de qué servicio o zona se habla aunque el nombre visible
cambie. Por ejemplo, `Evento privado` puede cambiar de redacción, pero
`evento_privado` sigue siendo el mismo servicio.

Reglas prácticas:

- El cliente no necesita memorizar ni usar esos códigos en conversaciones.
- En el Google Sheet deben quedar protegidos o visualmente ocultos.
- El cliente sí puede editar nombre, descripción, incluye, tarifa y duración.
- Para agregar un servicio nuevo, se define un código nuevo en minúsculas con
  guiones bajos antes de importarlo.

## Reglas de formato

- Fechas: `aaaa-mm-dd` — ejemplo: `2026-12-20`.
- Precios: pesos mexicanos, número sin `$`, comas ni espacios — ejemplo: `35000`.
- Porcentajes: número sin `%` — ejemplo: `10` significa 10%.
- Duraciones: minutos enteros — ejemplo: `90`.
- Booleanos: `si` o `no`.
- Códigos: minúsculas, sin acentos ni espacios; usa `_` — ejemplo: `evento_privado`.
- Teléfonos: formato internacional — ejemplo: `+52 222 000 0000`.
- Si un campo no aplica, déjenlo vacío; no borren la columna.

## Validación técnica

La banda no necesita ejecutar nada. Cuando el paquete esté aprobado, el equipo
técnico exporta una copia temporal desde el Google Sheet, la valida y la importa.
Después se conserva el Google Sheet como fuente operativa.

Validación de una exportación:

```bash
python3 tools/validate_intake.py <carpeta_exportada> --strict
```

`--strict` exige que no queden respuestas oficiales pendientes.

## Agenda y Google Calendar

La agenda **no se captura en este intake**. Las fechas y horarios saldrán del
Google Calendar del grupo. Esa integración permitirá consultar disponibilidad y,
después, apartar fechas/horarios desde el flujo autorizado.

## Nota de privacidad

La pestaña `03_musicos` contiene datos internos. El asistente sólo debe compartir
los contactos marcados como autorizados; no debe exponer teléfonos de músicos que
no estén autorizados.
