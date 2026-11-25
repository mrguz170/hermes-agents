# Paquete de intake — Rockers Kumbia

Versión del esquema: **intake-v1**

Propósito: capturar los datos oficiales que alimentarán el asistente de
contratación. Nada se publica sin que la agrupación revise y confirme este
paquete.

## Instrucciones rápidas

1. Abran los CSV en Excel o Google Sheets.
2. Revisen los renglones precargados: son una propuesta inicial, no la verdad
   oficial hasta que ustedes los confirmen.
3. No cambien nombres de archivo, nombres de columna ni el orden de columnas.
4. Guarden los CSV en UTF-8, separados por comas.
5. Devuelvan el paquete completo, aunque alguna tabla quede sólo con encabezado.

## Reglas de formato

- Fechas: `aaaa-mm-dd` — ejemplo: `2026-12-20`.
- Precios: pesos mexicanos, número sin `$`, comas ni espacios — ejemplo: `35000`.
- Porcentajes: número sin `%` — ejemplo: `10` significa 10%.
- Duraciones: minutos enteros — ejemplo: `90`.
- Booleanos: `si` o `no`.
- Códigos: minúsculas, sin acentos ni espacios; usa `_` — ejemplo: `evento_privado`.
- Teléfonos: formato internacional — ejemplo: `+52 222 000 0000`.
- Si un campo no aplica, déjenlo vacío; no borren la columna.

## Contenido del paquete

| Archivo | Alimenta | Obligatorio | Uso |
|---|---|---:|---|
| `01_catalogo_servicios.csv` | `cat_event_types` | Sí | Servicios ofrecibles, tarifa base y duración. |
| `02_zonas_recargos.csv` | `cat_zone_surcharges` | Sí | Zonas válidas y recargo por logística/traslado. |
| `03_agenda_bloqueada.csv` | `info_blocked_dates` | No | Fechas no disponibles para contratación. |
| `04_musicos.csv` | `cat_musicians` | Sí | Integrantes/comitiva; incluye contactos autorizados. |
| `05_politicas_faq.csv` | conocimiento editorial del agente | Sí | Políticas y respuestas oficiales a preguntas frecuentes. |
| `intake.manifest.yaml` | metadatos del paquete | Sí | Versión, tenant y archivos esperados para validación. |

## Criterios de aceptación antes de cargar

- Todos los códigos de servicio y zona son únicos.
- `tarifa_base_mxn`, `duracion_minutos` y `recargo_porcentaje` son numéricos.
- Toda fecha bloqueada tiene formato válido.
- Todo contacto autorizado tiene teléfono en formato internacional.
- `es_contacto_autorizado=si` sólo para personas/comitiva que sí pueden recibir
  derivaciones del asistente.
- Toda política/FAQ activa debe tener respuesta oficial.
- No incluir datos personales innecesarios ni cuentas bancarias en este paquete.

## Validación técnica

La banda no necesita ejecutar nada. Antes de importar, el equipo técnico valida
el paquete devuelto con:

```bash
python3 tools/validate_intake.py docs/intake --strict
```

`--strict` exige que no queden respuestas oficiales pendientes. El manifiesto
`intake.manifest.yaml` no se edita: define la versión y los archivos esperados.

## Nota de privacidad

`04_musicos.csv` contiene datos internos. El asistente sólo debe compartir los
contactos marcados como autorizados; no debe exponer teléfonos de músicos que no
estén autorizados.
