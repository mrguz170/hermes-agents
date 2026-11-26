# Guía para compartir la información inicial — Rockers Kumbia

## 1. Estructura en Google Drive

Estructura recomendada:

```text
Drive
├── Plantillas Hermes/
│   └── Intake maestro — PLANTILLA        (sólo lectura)
└── Clientes/
    └── Rockers Kumbia — Piloto Hermes/
        └── RK — Intake maestro           (única copia operativa)
```

La plantilla se copia **una sola vez** al iniciar el cliente. Si el equipo técnico
entrega un `.xlsx` bootstrap, ese archivo sólo sirve para crear el Google Sheet
inicial; después se trabaja en el Google Sheet nativo y el `.xlsx` no se sigue
editando. No se vuelven a crear copias: toda corrección se hace en la copia
operativa. No subir CSV sueltos ni crear archivos `final`, `final_v2` o
`corregido`.

Los CSV técnicos sólo los usa el equipo de implementación para validar/importar
una exportación aprobada.

## 2. Pestañas del Google Sheet maestro

| Pestaña | Qué capturar |
|---|---|
| `00_INICIO` | Estado, responsable, fecha de última revisión y notas. |
| `01_catalogo_servicios` | Servicios, descripciones, tarifas base y duración. |
| `02_zonas_recargos` | Zonas de cobertura y porcentaje de recargo. |
| `03_musicos` | Integrantes, comitiva y contactos autorizados. |
| `04_politicas_faq` | Políticas oficiales, preguntas frecuentes y tono. |

No crear pestaña de agenda bloqueada. La disponibilidad se tomará de Google
Calendar.

## 3. Permisos recomendados

- Compartir la carpeta con la comitiva como **Editor**.
- Compartir con el equipo técnico como **Editor** para validación inicial.
- Cualquier otra persona debe entrar como **Lector** o **Comentador**.
- Evitar que personas externas descarguen/copien el archivo mientras esté en
  captura.

## 4. Reglas para evitar versiones desordenadas

1. Toda corrección se hace en el mismo Google Sheet.
2. No enviar archivos por WhatsApp salvo capturas puntuales de apoyo.
3. No crear copias llamadas `final`, `final2`, `corregido`, etc.
4. Usar comentarios de Google Sheets para dudas.
5. Usar el historial de versiones de Google Drive si hay que revertir cambios.
6. El estado se controla en `00_INICIO`, no por nombres de archivo.

Estados sugeridos:

| Estado | Significado |
|---|---|
| `borrador` | La banda está capturando o corrigiendo. |
| `en_revision` | La banda terminó; el equipo técnico está validando. |
| `aprobado` | Los datos se pueden importar al piloto. |

## 5. Columnas técnicas

Las columnas `codigo` son llaves internas. No son para el público. Sirven para
mantener estable la identidad del servicio o zona aunque cambie el nombre visible.

Recomendación: proteger u ocultar esas columnas después de crear la hoja. La
banda puede editar nombres, descripciones, precios, duraciones, porcentajes y
respuestas, pero no debe cambiar códigos ya aprobados sin avisar al equipo técnico.

## 6. Google Calendar

La agenda del grupo será la fuente de disponibilidad.

Antes de la integración:

1. El calendario debe vivir en una cuenta de Google **del grupo** (no personal de un integrante ni del equipo técnico).
2. Definir si usarán un calendario existente o crear `Rockers Kumbia — Agenda`.
3. Registrar eventos con fecha, horario y ciudad/lugar cuando aplique.
4. Mantener eventos reales como ocupados; no usar sólo descripciones externas.
5. Compartirlo con la cuenta técnica que indique el equipo de implementación, con permiso de **"Hacer cambios en los eventos"**. No compartir contraseñas de Google.

Los eventos confirmados se agendarán automáticamente en este calendario con fecha, horario, ubicación y pin exacto en el mapa.

## 7. Qué significa “compartirlo” para empezar

No hace falta exportar nada. Basta con:

1. Completar el Google Sheet maestro.
2. Tener definido el Google Calendar del grupo.
3. Cambiar `estado_paquete` a `en_revision`.
4. Avisar al equipo técnico el enlace de la carpeta o archivo.
