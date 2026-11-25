# Plan para aplicar y encender RK-Demo

Fecha: 2026-11-25
Estado: propuesta operativa; pendiente de aprobación e implementación.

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

Agregar en el seed de desarrollo:

- tenant `Rockers Kumbia DEMO`, con GUID fijo distinto del tenant productivo;
- API key propia, derivada de `CLIENT_DEMO_CORE_API_KEY`;
- catálogo sintético con precios ficticios redondos;
- zonas demo;
- músicos/comitiva demo sin teléfonos reales;
- disponibilidad demo controlada.

Los datos productivos se cargan después desde el intake aprobado, no recapturándolos
sobre la demo.

### 4.2 Compose

Agregar servicio separado, por ejemplo:

- `hermes-client-rockers-demo`
- volumen `hermes-client-rockers-demo-data`
- red `client-rockers-demo-net`
- API key `CLIENT_DEMO_CORE_API_KEY`
- prefijo/etiqueta visible `[DEMO]` cuando el canal lo permita

No reutilizar el volumen ni la API key del tenant productivo.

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

## 9. Criterios de aceptación de RK-Demo

- [ ] Tenant demo separado, con API key separada.
- [ ] Sin teléfonos reales ni datos sensibles.
- [ ] Reset probado al menos dos veces.
- [ ] Cotización nunca visible al cliente antes de aprobación.
- [ ] Evento Calendar nunca creado antes de confirmación humana.
- [ ] Importación reproducible desde el intake aprobado.
- [ ] Logs/auditoría permiten reconstruir quién aprobó qué.
- [ ] Se puede repetir el guion completo sin intervención manual en BD.
