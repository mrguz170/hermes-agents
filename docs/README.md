# Análisis comparativo — Hermes + Bridge SaaS B2B

Documento de decisión arquitectónica para un producto de agentes operativos conectados inicialmente a Telegram, respaldados por un **Bridge/Core API propio y PostgreSQL**.

- **Fecha del análisis:** 24 de noviembre de 2026
- **Versión:** 2.2 — consolidación del análisis original + contra-análisis del plan *"Hermes por cliente + Vertical Slice + Agente del Dueño"* + revisión de la aclaración *"Telegram, WhatsApp y el rol de Hermes"* + revisión del *"Plan de Acción Definitivo"*, todos generados por otros modelos
- **Alcance:** arquitectura, despliegue Docker/VPS, aislamiento multi-tenant, confirmación determinista, enrutamiento de LLMs, seguridad, unit economics y gates de decisión
- **Estado:** recomendación con supuestos explícitos; no es una especificación de implementación cerrada
- **Base de evidencia:** el workspace no contenía un repositorio local que auditar. Las conclusiones sobre Hermes se basan en su documentación oficial. Las cifras de Hostinger aportadas por el usuario se contrastan con la página pública consultada. Ver la [sección 8](#8-registro-de-afirmaciones-y-estado-de-verificación) para el estado de verificación de cada afirmación crítica.

## Contenido

1. [Resumen ejecutivo y veredicto comparativo](#1-resumen-ejecutivo-y-veredicto-comparativo)
2. [Arquitectura e integración](#2-arquitectura-e-integración)
3. [Infraestructura, migración y aislamiento](#3-infraestructura-migración-y-aislamiento)
4. [Enrutamiento de modelos y unit economics](#4-enrutamiento-de-modelos-y-unit-economics)
5. [Multi-giro y agente del dueño](#5-multi-giro-y-agente-del-dueño)
6. [Hoja de ruta combinada](#6-hoja-de-ruta-combinada)
7. [Decisiones previas y gates de Fase 1 → Fase 2](#7-decisiones-previas-y-gates-de-fase-1--fase-2)
8. [Registro de afirmaciones y estado de verificación](#8-registro-de-afirmaciones-y-estado-de-verificación)
9. [Protocolo de revisión cruzada con otro modelo](#9-protocolo-de-revisión-cruzada-con-otro-modelo)
10. [Fuentes](#10-fuentes)

---

## 1. Resumen ejecutivo y veredicto comparativo

### Veredicto general

La estrategia es **viable como servicio B2B productizado y progresivamente automatizado**, pero todavía no como un SaaS multi-tenant escalable. La separación Hermes ↔ Bridge/PostgreSQL es correcta: **Hermes es la capa conversacional; el Bridge es la autoridad** sobre identidad, permisos, dinero, cuotas y transacciones.

Los riesgos principales no son C# vs. Python ni el precio del VPS:

1. **Validar sólo la conversación en Fase 1** y dejar para después la ejecución determinista, que es lo que diferencia al producto.
2. **Comprometer 24 meses de infraestructura** antes de conocer consumo, soporte y retención.
3. **Tratar los perfiles de Hermes como aislamiento de seguridad**, cuando no lo son.
4. **Dejar que el LLM participe en la autoridad transaccional** en lugar de limitarlo a interpretar lenguaje.
5. **Subestimar soporte y onboarding**, que probablemente costarán más que VPS + tokens.
6. **Diseñar la confirmación fuera del LLM sobre un mecanismo que Hermes no ofrece hoy** (ver [2.4](#24-confirmación-determinista-el-punto-más-delicado)).

### Qué aporta cada análisis

| Origen | Acierta en | Le falta |
|---|---|---|
| Análisis original | Cuándo comprometerse, qué medir, unit economics, migración, aislamiento real | Concreción de implementación y criterio de onboarding |
| Plan alternativo | Cómo construir: plantillas, digest fijado, 5 tablas, botón de confirmación, CLI break-glass, onboarding ≤30 min | Mecánica real de Telegram/Hermes, costos, egress, outbox, gates de negocio |
| Aclaración Telegram/WhatsApp | Bridge agnóstico al canal; no atarse a funciones exclusivas de Telegram | OTP visible para el LLM; WhatsApp por sesión vinculada (Baileys) |
| Plan de Acción Definitivo | Workflow MVP concreto (cotización/pedido + orden de cobro), DigitalOcean como alternativa mensual, bucket externo obligatorio, `max_concurrent_updates: 3` | OTP presentado como garantía, MVP omnicanal, backups después de conectar al cliente, fuente de catálogo/inventario indefinida |
| **Esta versión** | Combina todos y corrige los supuestos no verificados | Pendiente: spike de la Semana 0 |

### Veredicto por dimensión

| Dimensión | Recomendación | Matiz |
|---|---|---|
| Integración | **ASP.NET Core 10 + MCP HTTP stateless**, con REST mínimo | MCP como adaptador, no como núcleo del dominio |
| Prueba rápida | Un plugin Python puede ganar en un demo de 1–2 endpoints | Las “50 líneas” sólo cubren el happy path |
| Mantenibilidad | **Monolito modular .NET** | Sin microservicios por giro al inicio |
| Aprovisionamiento | **Semi-manual con plantillas** para 1–5 clientes | Ejecución, cuotas y costos sí 100 % automatizados |
| Hosting inicial | **Plan mensual de 2 vCPU/6–8 GB**, sin permanencia si es posible | APP 1 sólo con un agente muy restringido |
| Hosting de escala | **APP 4 a 24 meses, sólo tras superar gates** | Con las cifras del usuario cuesta $1.80/mes más que APP 3 |
| Aislamiento B2B | **Un contenedor por cliente**, límites medidos, red propia y egress controlado | Perfiles sólo dentro de una misma esfera de confianza |
| Canales | **Bridge agnóstico al canal en el dominio**; adaptador de identidad/notificación consciente del canal; **un solo canal en el MVP** | WhatsApp comercial sólo por **Cloud API**, no por Baileys/QR |
| Confirmación | **Piloto: `clarify` + verificación por hash en Bridge; después: entrega fuera de banda (código o enlace firmado) emitida por el Bridge** | El callback “directo al Bridge” no funciona; un OTP mostrado por el propio LLM no aporta seguridad |
| Enrutamiento LLM | **Barato en Hermes; potente, acotado y sin herramientas en Bridge** | Cálculos y emisión siempre deterministas |
| Consumo | **Una key de OpenRouter por tenant con `limit`** y conciliación | El Bridge no ve las llamadas que hace Hermes |
| Expansión | **Arquitectura modular por vertical; venta del mismo vertical primero** | Diversificar sólo después de 2–3 clientes repetibles |
| Agente del dueño | **Copiloto de operación con mínimo privilegio** | Nunca único plano de control ni superadministrador |

---

## 2. Arquitectura e integración

### 2.1 Comparación de alternativas

| Criterio | 1A: .NET REST + plugin Python | 1B: .NET MCP HTTP | 1C: FastAPI |
|---|---|---|---|
| Primera integración | Muy rápida y familiar | Rápida con SDK oficial | Rápida si se domina Python |
| Código en Hermes | Plugin propio | Configuración MCP | Plugin REST o MCP Python |
| Esquemas de herramientas | Duplicados Python/C# | Generados desde firmas C# | Pydantic/JSON Schema |
| Encaje con experiencia en C# | Medio | **Alto** | Bajo |
| Pruebas del dominio | Muy buenas | **Muy buenas** | Muy buenas |
| Depuración | HTTP simple | JSON-RPC/MCP, sesiones, timeouts | HTTP simple |
| Reutilización por otros agentes | Baja | **Alta, contrato estándar** | Media |
| Riesgo de mantenimiento | Plugin acoplado a versión de Hermes | Evolución del SDK/protocolo | Segundo stack |
| Uso recomendado | Spike o hooks puntuales (ver C en [2.4](#24-confirmación-determinista-el-punto-más-delicado)) | **Opción principal** | Sólo si el equipo es Python |

### 2.2 Estructura recomendada del Bridge

**Monolito modular ASP.NET Core sobre .NET 10 LTS**:

1. **Dominio:** tenants, borradores, operaciones, reglas del vertical.
2. **Aplicación:** casos de uso, autorización, transacciones, idempotencia y cuotas.
3. **Infraestructura:** PostgreSQL, OpenRouter, proveedor fiscal/pago, reloj, almacenamiento.
4. **Adaptadores:**
   - MCP HTTP **stateless** para Hermes; estado en PostgreSQL, nunca en la sesión MCP.
   - REST para `/health`, `/ready`, administración y reconciliación.
   - CLI `bridge-ctl` para emergencias, accesible sólo por SSH/Tailscale.

Contrato con Hermes:

- Una API key por agente, cliente y entorno, referenciada como `${BRIDGE_API_KEY}` en `config.yaml`; el valor sólo en el `.env` del perfil.
- Allowlist de herramientas MCP por perfil (`tools.include`).
- Herramientas de lectura separadas de las de escritura.
- Sin llamadas paralelas para mutaciones.
- Timeouts explícitos.
- Anotaciones `readOnlyHint`, `destructiveHint` e `idempotentHint` correctas, sin sustituir a la autorización:

| Herramienta | `readOnlyHint` | `destructiveHint` | `idempotentHint` | Motivo |
|---|:-:|:-:|:-:|---|
| `get_catalog`, `check_customer_status`, `get_draft_summary` | true | — | — | Sólo lectura |
| `prepare_operation` | false | **false** | false | Crea un borrador; es aditivo y no tiene efectos externos |
| `confirm_operation` | false | **true** | true (por `IdempotencyKey`) | Ejecuta la operación y sus efectos externos |
| `cancel_draft` | false | false | true | Anula un borrador no confirmado |
- Imagen de Hermes y versión del SDK MCP **fijadas por digest/versión**.

### 2.3 Modelo de datos mínimo

El plan alternativo propone 5 tablas; son necesarias pero no suficientes para operaciones con efectos externos.

| Tabla | Propósito | Campos clave |
|---|---|---|
| `Tenants` | Cliente, plan, estado, cuota | `Status` (`Active`, `Paused`), `MonthlyQuotaUsd`, `Vertical` |
| `ApiKeys` | Autenticación | `KeyHash` (SHA-256 suficiente para keys aleatorias), `Prefix`, `TenantId`, `Role` (`TenantAgent`, `OwnerAdmin`), `Scopes`, `ExpiresAt`, `LastUsedAt`, `RevokedAt` |
| `Drafts` | Borradores calculados por C# | `PayloadJson`, totales, `Version`, `Hash`, `ExpiresAt` |
| `Confirmations` | **Nueva.** Prueba de aprobación | `DraftId`, `DraftHash`, `ActorId`, `Channel`, `ConfirmedAt`, `ExpiresAt` |
| `Operations` | Ejecución con máquina de estados | `Status`, `IdempotencyKey`, `ExternalRef`; único `(TenantId, IdempotencyKey)` |
| `Outbox` | **Nueva.** Efectos externos y reconciliación | `OperationId`, `Attempts`, `NextAttemptAt`, `LastError` |
| `UsageLogs` | Consumo y latencia | Ver [4.3](#43-medición-de-consumo-corrección-clave) |
| `AuditLog` | **Nueva.** Acciones administrativas y críticas | `Actor`, `Action`, `Target`, `Reason`, `CorrelationId` |

Máquina de estados de una operación:

```text
Draft → Confirmed → Submitting → Completed
                       ├→ NeedsReconciliation
                       └→ Failed
```

Reglas:

- `prepare_*` valida, obtiene precios del catálogo, calcula en backend y guarda el borrador.
- La confirmación queda ligada a `draft_id + versión + hash + tenant + actor + expiración`.
- La `IdempotencyKey` se deriva de algo estable (`draft_id + version`), **nunca la inventa el LLM** ni depende de identificadores de un canal concreto.
- La restricción única garantiza cero duplicados **dentro de PostgreSQL**. Para el caso “el proveedor ejecutó, el proceso murió antes del commit” se necesitan `Outbox`, `NeedsReconciliation` y un job contra el proveedor.
- No mantener transacciones SQL abiertas durante llamadas al LLM o a terceros.
- No reintentar a ciegas una escritura con resultado desconocido.
- Aislamiento con query filters + PostgreSQL RLS; el rol de la aplicación no es owner, superuser ni `BYPASSRLS`.

### 2.4 Confirmación determinista: el punto más delicado

#### Qué protege realmente cada mecanismo

Una confirmación puede proteger contra tres amenazas distintas, y conviene no confundirlas:

| Amenaza | Ejemplo |
|---|---|
| **T1. Desajuste** | El LLM confirma un borrador distinto, desactualizado o expirado |
| **T2. Confirmación no humana** | El LLM, por alucinación o *prompt injection*, llama a `confirm_*` sin que el humano lo haya pedido |
| **T3. Resumen falseado** | El humano confirma algo distinto de lo que se ejecuta porque el LLM le resumió mal el borrador |

**Regla de oro:** un mecanismo sólo protege contra T2 y T3 si **el secreto o el resumen llegan al humano por un camino que el LLM no controla**. Si el código o el resumen pasan por el LLM, el LLM puede reutilizarlos o alterarlos.

#### Corrección 1: callback de Telegram “directo al Bridge”

El plan alternativo propone un botón *Inline Keyboard* cuyo callback llega “directo al Bridge”. **Esa mecánica no funciona tal cual**:

- Un bot de Telegram tiene **un único consumidor de updates**: `getUpdates` o webhook, mutuamente excluyentes. Un segundo poller provoca conflicto 409.
- Un `callback_query` es un update más: si Hermes hace polling del bot, el callback **llega a Hermes, no al Bridge**.
- La documentación de Hermes indica: *“Persistent agent-authored action buttons are not a generic Hermes feature yet.”* Sus botones de `clarify` devuelven la respuesta **al LLM**.
- Compartir el token del bot con el Bridge duplica un secreto crítico.

#### Corrección 2: OTP generado por el Bridge y mostrado por Hermes

La aclaración sobre WhatsApp propone que el Bridge genere un código (`8492`), Hermes lo muestre al usuario y el usuario lo repita. Afirma que *“el LLM no puede inventar ni adivinar el código porque nunca lo conoció”*. **Eso es falso:** el código llega a Hermes **en la respuesta de la herramienta `prepare_operation`**, por lo que está en el contexto del LLM. Un modelo que alucine o reciba una inyección puede llamar `confirm_operation(draft_id, "8492")` sin intervención humana.

Ese OTP **equivale a la opción E** (hash/versión ligados al borrador). Protege contra T1, pero **no contra T2 ni T3**. Tampoco es más fuerte que un `draft_hash`, y añade fricción para el usuario.

Lo que sí es correcto de la aclaración:

- El diseño **no debe atarse a una función exclusiva de Telegram**.
- El flujo `prepare → confirmación → confirm` debe ser **idéntico en cualquier canal**.
- El enlace web firmado es agnóstico al canal.

#### Opciones de confirmación

| Opción | T1 | T2 | T3 | Agnóstica al canal | Coste / riesgo | Cuándo |
|---|:-:|:-:|:-:|:-:|---|---|
| **E. `clarify` + `confirm_operation(draft_id, version, hash)`** | ✔ | ✘ | ✘ | ✔ | Mínimo. El código o hash viaja por el LLM; un OTP mostrado por Hermes es una variante de esta opción | **Piloto con un operador y montos bajos** |
| **F. Código fuera de banda emitido por el Bridge** (SMS, email o mensaje del Bridge por la API oficial del canal, con resumen canónico + código); el usuario lo escribe en el chat | ✔ | ✔ | ✔* | ✔ | El LLM no conoce el código hasta que el humano lo escribe. *T3 cubierto sólo si el mensaje fuera de banda incluye el resumen canónico | **Primera mejora; varios operadores o montos medios** |
| **D. Enlace web firmado de un solo uso** con resumen canónico renderizado por el Bridge | ✔ | ✔ | ✔ | ✔ | Endpoint público con TLS; identidad por posesión del enlace + expiración corta, o login | **Montos altos o requisitos de auditoría** |
| A. Bot de Telegram separado, propiedad del Bridge | ✔ | ✔ | ✔ | ✘ | Específico de Telegram; un segundo bot | Sólo si el producto se queda en Telegram |
| B. Webhook en Hermes + proxy que reparte updates | ✔ | ✔ | ✘ | ✘ | Componente en la ruta de todos los mensajes | No recomendado |
| C. Plugin Python que intercepte respuestas de botón | ✔ | ✔ | ✘ | ✘ | Hooks **no verificados**; acoplado a versión y canal | Sólo si el spike lo confirma |

Requisitos comunes:

- Código de ≥6 dígitos o alfanumérico, de un solo uso, ligado a `draft_id + version + hash + tenant + actor`, expiración de 5–10 minutos.
- Límite de intentos (p. ej. 5) y bloqueo del borrador al superarlo.
- Almacenar el código como hash; no registrarlo en logs.
- El Bridge rechaza confirmaciones genéricas (“sí, dale”) sin código o hash.
- El resumen que ve el humano lo genera el Bridge como texto canónico, nunca el LLM, para cubrir T3.

#### Corrección 3: el OTP del “Plan de Acción Definitivo”

El plan definitivo mantiene un OTP de 4–6 dígitos devuelto por `prepare_operation` y, en su Semana 2, afirma que los códigos *“bloquean cualquier ejecución no autorizada”*. **Esa afirmación es falsa** por la misma razón que la corrección 2. El OTP bloquea confirmaciones genéricas y borradores desactualizados (T1), pero no al LLM (T2) ni un resumen falseado (T3).

Es aceptable **sólo como implementación de la opción E en el piloto**, con estas condiciones:

| Condición | Valor |
|---|---|
| Operadores autorizados por tenant | 1 |
| Monto máximo por operación | Fijado por contrato (p. ej. equivalente a una venta típica) |
| Longitud | **≥6 dígitos**, no 4 |
| Intentos | Máximo 5; después el borrador queda bloqueado |
| Almacenamiento | Hash; nunca en logs |
| Resumen | Texto canónico del Bridge, que Hermes debe reproducir literal (sigue siendo T3 no cubierto) |
| Comunicación al cliente | “Verificación de borrador”, no “seguridad contra el agente” |

La prueba de la Semana 2 debe medir lo que el OTP sí garantiza (rechazo de “sí, dale”, de borradores expirados y de intentos excedidos) y documentar explícitamente el experimento de *prompt injection* de [9.5](#95-experimentos-que-resuelven-desacuerdos) como riesgo conocido.

**Decisión recomendada:** E en el piloto con un solo operador y montos bajos. Antes de tener varios operadores o montos significativos, pasar a **F o D**, que son agnósticas al canal. A, B y C quedan descartadas como camino principal porque atan el diseño a Telegram.

### 2.5 Canales: Telegram y WhatsApp

**Principio correcto:** Hermes abstrae el canal y el **dominio del Bridge es agnóstico al canal**. Al dominio no le importa si el mensaje llegó por Telegram o WhatsApp.

**Matiz:** “agnóstico” no significa “sin conocimiento de canales”. El Bridge necesita un **adaptador de identidad y notificación**:

- Mapear al actor (`telegram_user_id`, número de WhatsApp) con un `Actor`/`TenantUser` interno, para autorización y auditoría.
- Enviar códigos o enlaces de confirmación fuera de banda (opción F/D).
- Aplicar reglas del canal, como la ventana de 24 h de WhatsApp.

#### Un solo canal en el MVP

El plan definitivo propone un MVP “100 % omnicanal” en 4 semanas. Eso duplica el alcance: verificación del negocio ante Meta, webhook público, ventana de 24 h sin plantillas en Hermes, dos configuraciones de gateway y dos rondas de pruebas de aceptación. Recomendación:

- **MVP:** un solo canal, el que el cliente piloto ya usa con sus compradores.
- **Telegram** es el más rápido de habilitar; **WhatsApp Cloud API** suele ser el que exige el mercado mexicano, pero requiere iniciar la verificación de Meta **antes** de la Semana 1.
- **Segundo canal:** durante el piloto, como prueba de que el dominio es realmente agnóstico (no debe requerir cambios en C#).

#### WhatsApp: dos integraciones muy distintas en Hermes

| Criterio | **Baileys (QR / dispositivo vinculado)** | **WhatsApp Business Cloud API** |
|---|---|---|
| Tipo | No oficial: emula WhatsApp Web | **Oficial de Meta** |
| Riesgo de baneo | **Sí**, documentado por Hermes | No |
| Requisitos | Node.js 20+, teléfono, sesión local | Meta Business, app de Meta, número dedicado, **URL HTTPS pública** |
| Ruptura por actualizaciones | WhatsApp cambia el protocolo y obliga a actualizar y re-emparejar | Estable |
| Botones nativos | Encuestas para `clarify`; texto como respaldo | Quick-reply/listas para `clarify`, aprobaciones y confirmaciones |
| Mensajes iniciados por el bot | Desaconsejado | Fuera de la ventana de 24 h requiere **plantillas aprobadas** (Hermes aún no las implementa) |
| Uso recomendado por Hermes | Proyectos personales, demos | **Bots de negocio reales** |

La aclaración y el plan definitivo (“respaldar el volumen donde vive la sesión vinculada”) asumen la vinculación por QR para clientes. **Para un producto B2B comercial, eso es un riesgo inaceptable**: un baneo deja al cliente sin canal y la propia documentación de Hermes lo desaconseja para negocio. Además, mantener la sesión en el volumen protege contra reinicios, no contra baneos ni cambios de protocolo.

Consecuencias de usar Cloud API:

- **Ingress público:** Meta entrega por webhook. Hace falta un reverse proxy con TLS o Cloudflare Tunnel con nombre (no el *quick tunnel*, cuya URL rota). Eso cambia la regla de “ningún puerto publicado” de [3.4](#34-aislamiento-y-redes): sólo el endpoint del webhook, con verificación de firma (`App Secret`).
- **Token permanente de System User** por cliente; secreto de alto valor.
- **Ventana de 24 h:** cron, recordatorios y resultados asíncronos fallan fuera de ella hasta que Hermes soporte plantillas. Si el producto necesita notificaciones proactivas, hay que enviarlas desde el Bridge con plantillas propias.
- **Costos de Meta** por mensaje o conversación según categoría y país: deben entrar en el COGS de [4.5](#45-esquema-comercial).
- **Verificación del negocio** de cada cliente ante Meta: tiempo adicional de onboarding, fuera de los 30 minutos.

#### Notas de voz

- Correcto: usar **STT remoto**, no `faster-whisper` local en contenedores de 768 MB.
- Los proveedores documentados por Hermes son **Groq Whisper, OpenAI Whisper/Nous y local**. **No hay evidencia de que OpenRouter ofrezca el endpoint de transcripción**: verificar antes de asumirlo.
- El STT es otro subprocesador que recibe datos de los clientes, y otro costo variable por minuto de audio.

#### Egress

Los destinos dependen de la integración:

- **Cloud API:** salida sólo a `graph.facebook.com` y la descarga de medios; la entrada llega por webhook.
- **Baileys:** muchos dominios y rangos de IP de WhatsApp que cambian. Es inviable mantenerlo en una allowlist por dominio con iptables; hace falta un proxy de salida. Otro motivo para no usarlo en producción.

### 2.6 Por qué no 1A ni 1C como arquitectura principal

- **1A:** un plugin de ~50 líneas no cubre schemas versionados, timeouts, cancelación, reintentos diferenciados, errores útiles, correlación, idempotencia, resultado incierto, rotación de credenciales ni pruebas tras actualizar Hermes. Además, la imagen oficial tiene `/opt/hermes` inmutable y las dependencias del plugin deben gestionarse aparte.
- **1C:** escribir el Bridge en Python no elimina la necesidad de entender Hermes. La experiencia en C# aporta más valor operativo que la uniformidad de lenguaje.

---

## 3. Infraestructura, migración y aislamiento

### 3.1 Dimensionamiento

**APP 1 (1 vCPU / 4 GB) es suficiente** para un único gateway con LLM remoto, pocos usuarios, sin navegador, sin STT local, sin sandbox Docker, sin subagentes y con concurrencia Telegram de 2–4.

**No es recomendable** para Hermes + Bridge + PostgreSQL + agente del dueño, ni para backups bajo carga o varios clientes.

Límites por contenedor de cliente (punto de partida, **a medir**):

| Parámetro | Valor inicial | Nota |
|---|---|---|
| Memoria | 768 MB | Medir RSS p95/máx real con tráfico; fijar 1.5× ese valor |
| CPU | 0.5 | Vigilar picos en compactación de contexto, adjuntos y backups |
| PIDs | 100–200 | Validar con s6-overlay y procesos MCP stdio si existen |
| `max_concurrent_updates` | 2–4 | Default de Hermes: 32 |
| `agent.max_turns` | 10–20 | Default amplio |

En Docker Compose se usa `mem_limit`/`cpus`/`pids_limit` o `deploy.resources`, no los flags `--memory`/`--cpus` de `docker run`.

Presupuesto de RAM para 5 clientes + dueño en 8 GB: sumar también Bridge (.NET), PostgreSQL (`shared_buffers` + conexiones), sistema operativo, caché de páginas y margen para backups. La cifra de “~4.5 GB” sólo cuenta los agentes.

### 3.2 Opciones de hosting

| Opción | Compromiso | Total / mes aprox. | Comentario |
|---|---|---:|---|
| Hostinger APP 1 (cifra del usuario) | 1 mes | $14.99 | Sólo piloto restringido |
| Hostinger APP 3 (cifra del usuario) | 24 meses | $8.99 → **$215.76 total** | Pago anticipado |
| Hostinger APP 4 (cifra del usuario) | 24 meses | $10.79 → **$258.96 total** | +$43.20 en 24 meses vs. APP 3 |
| DigitalOcean 8 GB + PostgreSQL en contenedor (plan definitivo) | Mensual | **≈ $48 — por verificar** | Sin permanencia; PostgreSQL propio con archivado WAL |
| DigitalOcean 8 GB + PostgreSQL administrado | Mensual | **≈ $60–70 — por verificar** | Aporta PITR, pero multiplica el costo fijo |
| Bucket S3/Spaces para backups (complemento obligatorio) | Mensual | **≈ $5 — por verificar** | Necesario con cualquier proveedor |

Notas:

- La página pública de Hostinger mostraba otros precios promocionales (APP 3 a $9.99, APP 4 a $11.99), **pago anticipado** y renovaciones superiores. Presupuestar con precio de checkout, IVA y **renovación**.
- **Verificar en el spike** que Hostinger ofrezca realmente un plan APP **mensual**; la página consultada sólo mostraba pago anticipado. Si no existe, la alternativa mensual es DigitalOcean o un VPS KVM de Hostinger con facturación mensual.
- Hostinger anuncia root, multi-contenedor y `docker-compose` personalizado en la línea APP; la línea APP se presenta como “aplicación gestionada”. **Verificar** que admita Bridge + PostgreSQL + varios Hermes en un mismo Compose antes de pagar.
- Cambiar de proveedor altera el unit economics: con 1–5 clientes a $100–200, $60–70 fijos pesan en el margen; si se elige, el precio debe absorberlo.

**Secuencia recomendada:**

1. Plan mensual sin permanencia de 2 vCPU/6–8 GB (APP 2 o equivalente) para construir y pilotar.
2. APP 1 sólo si no hay alternativa mensual y el piloto es muy restringido.
3. APP 4 a 24 meses **sólo tras superar los gates**.
4. PostgreSQL administrado sólo si el precio lo cubre; si no, PostgreSQL propio con archivado WAL.

### 3.3 Migración del agente entre servidores

`hermes profile create --clone/--clone-all` **no es una migración**: excluye `state.db`, sesiones, cron y credenciales de mensajería. Para conservar historial y bot:

1. **Inventario:** versión y digest de Hermes, configuración, perfiles, cron, modo polling/webhook, operaciones en curso.
2. **Backup:** `hermes backup` completo + copia externa cifrada (incluye `.env` y credenciales: archivo muy sensible).
3. **Drenaje y parada:** impedir nuevas operaciones; detener gateway, dashboard, cron y cualquier escritor.
4. **Copia consistente:** directorio completo, incluidos `state.db` y sidecars WAL, sesiones, memorias, plugins, skills, cron, `home/` y recibos de Telegram; conservar UID/GID y permisos.
5. **Mismo digest primero:** no migrar y actualizar Hermes a la vez.
6. **Validación sin mensajería:** `doctor`, `PRAGMA integrity_check`, perfiles, sesiones y MCP.
7. **Cutover:** el viejo detenido; probar mensaje, historial, memoria, skill, cron y herramienta. En webhook, cambiar URL sin doble recepción.
8. **Rollback acotado:** conservar el servidor viejo detenido; si el nuevo aceptó escrituras, reconciliar antes de volver.

Telegram y los efectos externos son **at-least-once**: tras un crash, la cola preservada puede reentregar un update procesado a medias. La idempotencia del Bridge es obligatoria.

Alternativa del plan alternativo: arrancar directamente en el servidor definitivo evita la migración, a cambio de comprometer más gasto antes de validar. Es aceptable si el plan es mensual.

**La migración de la Etapa 2 no es sólo Hermes.** Con Bridge y PostgreSQL en el mismo host, el runbook incluye además:

- **PostgreSQL:** restaurar en el host nuevo desde el backup base + WAL archivado, poner la aplicación en modo sólo lectura o detenida durante el corte y verificar la última transacción antes de abrir escrituras.
- **Bridge:** misma versión, mismos secretos (keys de OpenRouter, Management key) y verificación de `/ready`.
- **Outbox:** drenarlo o pausarlo antes del corte para no ejecutar efectos externos dos veces.
- **WhatsApp Cloud API:** actualizar la URL del webhook en Meta o mover el Cloudflare Tunnel con nombre al host nuevo, sin que dos gateways reciban a la vez.
- **Enlaces firmados (opción D):** el dominio público debe apuntar al host nuevo; los enlaces pendientes caducan o se reemiten.

### 3.4 Aislamiento y redes

Los perfiles de Hermes y el dashboard `--isolated` **no son frontera de seguridad**: un agente con herramientas locales puede leer archivos de perfiles hermanos del mismo usuario. Por eso: **un contenedor por cliente**.

```text
Hermes cliente 1 ── net_cliente_1 ─┐
Hermes cliente 2 ── net_cliente_2 ─┼── Bridge ── backend_net (internal) ── PostgreSQL
Agente del dueño ── net_owner ─────┘
           │
           └── egress controlado → api.telegram.org, openrouter.ai
```

- PostgreSQL sólo en `backend_net` con `internal: true`.
- Ningún puerto de PostgreSQL, Bridge, dashboard o API de Hermes publicado a Internet; administración por SSH/Tailscale/VPN.
- **Excepciones controladas de ingress:** el webhook de WhatsApp Cloud API (ver [2.5](#25-canales-telegram-y-whatsapp)) y, si se usa la opción D, la página de confirmación firmada. Ambas detrás de reverse proxy con TLS o Cloudflare Tunnel con nombre, con verificación de firma y rate limit.
- **Egress:** Hermes necesita salir a Telegram y OpenRouter. Si `net_cliente_X` es `internal: true`, Hermes deja de funcionar; si no lo es, tiene salida libre. Para que “sólo habla con el Bridge y sus proveedores” sea cierto, aplicar allowlist en la cadena `DOCKER-USER` o forzar un proxy de salida.
- Nunca montar `/var/run/docker.sock` en un agente.
- Deshabilitar terminal, navegador, ejecución de código y delegación salvo necesidad.
- Contenedores separados comparten kernel: no sustituyen hardening ni límites.

### 3.5 Identidad y secretos

```text
X-Api-Key → hash/lookup → ApiKey activa → TenantId + Role + Scopes
```

Nunca aceptar `TenantId` desde body o cabecera opcional.

- Keys aleatorias, almacenadas como SHA-256, con prefijo identificable, expiración, scopes y rotación.
- Keys distintas para Hermes de cada cliente, Bridge, dueño y automatizaciones.
- Rate limit por key, tenant y herramienta.
- Logs sin keys ni payloads sensibles.
- Ni el agente del cliente ni el del dueño tienen herramientas para leer `.env`, variables de entorno o llaves.
- El `identity_header` MCP identifica el perfil, no al humano que escribió el mensaje. Con varios operadores por cliente, usar las opciones F o D de [2.4](#24-confirmación-determinista-el-punto-más-delicado), mapeando cada identidad de canal a un `Actor` interno.
- Un código de confirmación que el Bridge devuelve a Hermes en la respuesta de una herramienta **no es un secreto frente al LLM**.
- La **Management key de OpenRouter** (la que crea y limita las keys por tenant) es el secreto de mayor valor del sistema: sólo en el Bridge o en `bridge-ctl`, nunca en contenedores Hermes ni accesible mediante herramientas del agente del dueño. Si se compromete, alguien puede crear keys sin límite.
- Si hay CFDI: los **certificados CSD** del cliente son secretos de máximo valor; nunca en contenedores de Hermes.

### 3.6 Backups y continuidad

| Componente | Método | RPO objetivo |
|---|---|---|
| PostgreSQL | Archivado WAL (pgBackRest/WAL-G) a almacenamiento S3 o PITR administrado; `pg_dump` diario como copia adicional | **≤5 min** |
| Hermes | `hermes backup` o API de backup de SQLite; nunca copiar la carpeta con el gateway escribiendo | ≤24 h |
| Secretos | Copia cifrada separada | — |

- Backups cifrados y **fuera del VPS**; los backups/snapshots de Hostinger no están cifrados en reposo y un snapshot expira en 1 día.
- Restauración probada en un host limpio, no sólo backup.
- Privacidad: `data_collection: deny`, ZDR/allowlist de proveedores si aplica; minimizar datos personales/fiscales enviados a OpenRouter; documentar subprocesadores.
- **Orden:** backups cifrados, restauración probada y restricción de egress deben estar listos **antes** de conectar al primer cliente, no después.

### 3.7 Observabilidad y alertas

El agente del dueño depende del Bridge, de OpenRouter y de Telegram: si cualquiera falla, **no puede avisar de su propia caída**. Hace falta una capa de monitoreo independiente:

| Señal | Mecanismo | Alerta |
|---|---|---|
| Disponibilidad del Bridge y del webhook | Monitor externo (p. ej. UptimeRobot, Better Stack, Healthchecks.io) sobre `/health` expuesto de forma restringida o vía heartbeat saliente | Email/SMS/push, **no** por el bot de Telegram del producto |
| Gateway Hermes de cada tenant | Heartbeat saliente desde un cron del host (`docker inspect`, `hermes gateway status`) | Igual |
| Jobs de backup y archivado WAL | Heartbeat al terminar cada job; alerta si falta | Igual |
| Outbox atascado / `NeedsReconciliation` | Métrica en el Bridge + reporte en `get_business_pulse` | Bot del dueño + email |
| Consumo de OpenRouter | Alertas 50/80/95/100 % por key | Bot del dueño + email |
| Recursos del host | CPU, RAM, disco, OOM kills | Email |

Logs estructurados con `correlation_id` y `TenantId`, rotación y retención definida (p. ej. 30 días). Sin payloads sensibles ni secretos.

---

## 4. Enrutamiento de modelos y unit economics

### 4.1 Dónde cambiar de modelo

| Trabajo | Responsable |
|---|---|
| Conversación y selección ordinaria de herramientas | Modelo económico en Hermes |
| Extracción compleja de texto no estructurado | Modelo potente llamado por el Bridge |
| Impuestos, totales y redondeos | **Código determinista** |
| Autorización y cuotas | **Bridge** |
| Confirmación y ejecución | **Máquina de estados** |
| Respuesta final | Modelo económico con resultados estructurados |

**Elección del modelo económico:** por evaluación, no por nombre. Candidatos típicos (familias Flash, mini, Haiku o DeepSeek vía OpenRouter) se prueban con los ≥20 casos dorados en español del vertical, midiendo éxito de tool calling, argumentos correctos, respeto del resumen canónico, latencia p95 y costo por operación aceptada. Se fija el modelo y la versión exacta; cualquier cambio repite la evaluación.

La llamada potente del Bridge: una sola, sin herramientas, JSON Schema estricto, tokens máximos, payload mínimo y sin capacidad de ejecutar. Se activa por operación o por condiciones objetivas (campos faltantes, validación fallida), no porque el LLM diga que algo “parece complejo”.

Flujo:

1. Hermes identifica la intención y llama `prepare_*`.
2. El Bridge valida; si hace falta, llama al modelo potente.
3. El Bridge calcula y guarda el borrador.
4. Hermes muestra el resumen devuelto.
5. Confirmación según [2.4](#24-confirmación-determinista-el-punto-más-delicado).
6. El Bridge verifica hash, versión, actor, cuota e idempotencia y ejecuta.

### 4.2 Latencia y ahorro real

```text
Hermes (n llamadas) + LLM potente del Bridge + API externa/BD + Hermes (respuesta)
```

- Una conversación no es una inferencia: un ciclo con herramientas implica varias llamadas.
- Cambiar el modelo principal a mitad de sesión **invalida el prompt cache**; Hermes advierte que puede costar más que el ahorro por token.
- `fallback_providers` es disponibilidad, no routing por complejidad; `provider_routing` de OpenRouter elige proveedor para un modelo.
- Bloquear `/model` para usuarios de clientes.
- Medir el ahorro con A/B sobre workflows reales: costo por operación aceptada, llamadas por operación, tokens (entrada/salida/caché), tasa de corrección humana, éxito de tool calling, p50/p95 y costo de reintentos.

### 4.3 Medición de consumo: corrección clave

El plan alternativo asume que `UsageLogs` registra cada llamada a OpenRouter. **Las llamadas conversacionales las hace Hermes directamente**, así que el Bridge sólo vería las suyas.

| Opción | Ventaja | Inconveniente |
|---|---|---|
| **Key de OpenRouter por tenant y por componente (Hermes/Bridge), con `limit` + `limit_reset: monthly`, y job de conciliación vía API de gestión** | Límite duro real; sin cambiar la ruta crítica | Granularidad por key, no por operación |
| Bridge como proxy OpenAI-compatible para Hermes | Control y trazabilidad totales | El Bridge entra en la ruta de cada token |
| Métricas locales de Hermes (`/usage`, `insights`) | Sin desarrollo | Local por contenedor, difícil de agregar |

**Recomendación:** la primera opción. `UsageLogs` guarda las llamadas del Bridge con detalle y las del agente se concilian por key.

Campos de `UsageLogs`:

```text
tenant, actor, correlation_id, session_id, operation_id, source (hermes|bridge),
tool, provider, model, input/output/cached/reasoning tokens,
costo reportado, latencia, retry/fallback, idempotency_key, resultado, motivo de fallo
```

Conciliar contra OpenRouter (objetivo ±5 %); las estimaciones locales no son la fuente definitiva.

### 4.4 Controles contra bucles de costo

- `agent.max_turns` 10–20; hard stops de loops activos; subagentes deshabilitados.
- `max_concurrent_updates` 2–4.
- Una llamada potente por intento de preparación.
- Cuota diaria/mensual y por operación en el Bridge, con reserva atómica en PostgreSQL.
- Límite duro por key de OpenRouter; alertas al 50/80/95/100 %.
- Reintentos sólo con backoff, jitter e idempotencia.
- `supports_parallel_tool_calls: false` para mutaciones.
- `spend_limit` MCP como freno adicional, no como cuota contable.
- Kill switch por tenant independiente del agente del dueño (`bridge-ctl pause <tenant>`).

### 4.5 Esquema comercial

**Setup $150–$300:** con 20 h de discovery, configuración, pruebas y capacitación equivale a $7.50–$15/h, antes de costos. Sólo es razonable con un paquete productizado de pocas horas; discovery e integraciones a medida se cobran aparte. No descontarlo en el piloto.

**Mensualidad $100–$200:**

```text
COGS mensual por tenant =
  LLM Hermes + LLM Bridge + STT/TTS y APIs externas
+ mensajería de Meta (WhatsApp Cloud API) y SMS/email de confirmación fuera de banda
+ fee de compra de créditos (OpenRouter Standard: 5.5 %)
+ (VPS + base de datos + backups + observabilidad) / tenants activos
+ soporte variable
```

Ejemplo ilustrativo (no pronóstico): lista $150, piloto al 50 % = $75, infraestructura + LLM + terceros $40, soporte 2 h × $20 = $40.

| Escenario | Margen sin soporte | Margen con soporte |
|---|---:|---:|
| Lista, $150 | 73.3 % | **46.7 %** |
| Piloto, $75 | 46.7 % | **−6.7 %** |

Con DigitalOcean + PostgreSQL administrado y pocos clientes, la parte fija por tenant sube: recalcular antes de elegirlo.

Estructura recomendada:

- Setup sin descuento y alcance cerrado.
- Descuento piloto de 2–3 meses con fecha de fin.
- Precios netos de IVA y una moneda contractual principal.
- Volumen/costo incluido, nunca “ilimitado”; overage autorizado o hard stop.
- Soporte y cambios de alcance definidos.
- Revisión de precio si cambian modelo o proveedor.

---

## 5. Multi-giro y agente del dueño

### 5.1 Multi-giro

- **Arquitectura:** núcleo horizontal + módulos verticales.
- **Comercial:** replicar el mismo vertical antes de abrir otro.

Núcleo: identidad, tenants, keys, roles, cuotas, consumo, auditoría, idempotencia, confirmaciones, outbox, entitlements de herramientas y configuración versionada.

Cada vertical: contratos, reglas, workflows, catálogo de herramientas, skills/SOUL distribuibles y suite de aceptación.

Antipatrones: `if tenant == "x"`; un prompt gigante con todos los giros; copiar un contenedor y modificar código; skills sin versión; herramientas expuestas a tenants que no las contrataron; memoria compartida; módulos que se saltan la autenticación.

**Criterio de onboarding (del plan alternativo):** dar de alta un cliente del mismo vertical debe tomar **≤30 minutos de aprovisionamiento**: crear bot en `@BotFather`, insertar `Tenant`, generar `ApiKey`, copiar `.env.template` y `docker compose up -d`. Si requiere tocar C#, el vertical slice está mal aislado. Ese tiempo excluye discovery, personalización de SOUL/skills y capacitación, que se miden aparte.

Antes de abrir otro giro: 2–3 clientes del primero, segundo onboarding sin fork, regresión por vertical y distribuciones de Hermes versionadas.

### 5.2 Agente del dueño

Contenedor (`hermes-owner`) y bot propios, allowlist con tu `telegram_user_id`, red `net_owner` y key `OwnerAdmin` con scopes específicos.

Herramientas `admin:*` permitidas:

- `get_business_pulse`: operaciones, consumo por tenant (conciliado por key) y margen estimado.
- `inspect_errors`: fallos por tenant o `correlation_id`, con datos sensibles redactados.
- `prepare_admin_action`: acción administrativa en dos pasos, con motivo y auditoría.

Política por tipo de acción:

| Acción | Riesgo | Confirmación |
|---|---|---|
| Pausar tenant, revocar key | Reduce exposición | Un toque + motivo |
| Reanudar tenant | Medio | Un toque + motivo |
| **Subir cuota, rotar keys, cambiar precios** | **Aumenta exposición o gasto** | Tope máximo por acción y por día **o** segundo factor fuera de Telegram |
| Emitir facturas, reembolsos | Alto | Fuera del agente |

Nunca: leer secretos, SQL arbitrario, shell, Docker socket, acceso directo a PostgreSQL, todos los transcripts por defecto, modificar sus propios permisos, acciones autónomas por cron, una master key reutilizable.

**Break-glass:** `bridge-ctl` por SSH/Tailscale para pausar, revocar y consultar auditoría si Telegram, OpenRouter o Hermes fallan.

**Probar con el dueño no prueba al cliente:** el agente del dueño usa `OwnerAdmin`. Hace falta además un **tenant sandbox “Cliente 0”** con rol `TenantAgent` y datos ficticios para ejercitar aislamiento, cuotas y RLS.

---

## 6. Hoja de ruta combinada

Las 4–5 semanas son **construcción**; la validación ocurre en el piloto medido posterior. Respecto al plan definitivo, el cambio principal es que **backups, restauración, egress y monitoreo se hacen antes de conectar al cliente**, no después.

| Semana | Entregable | Validación |
|---|---|---|
| **0 (48 h)** | **Spike de riesgos**: (1) RSS/CPU reales de un contenedor Hermes con tráfico; (2) creación de keys con `limit` y consulta de consumo vía Management API de OpenRouter; (3) precio real de checkout, existencia de plan **mensual** y soporte multi-contenedor del hosting; (4) canal del MVP y, si es WhatsApp, número de prueba de Meta + webhook por Cloudflare Tunnel con nombre; (5) proveedor de STT (Groq/OpenAI) y su costo por minuto; (6) proveedor de entrega fuera de banda para F (SMS/email); (7) fuente de catálogo, precios e inventario del cliente | Elimina los supuestos de mayor riesgo antes de diseñar sobre ellos |
| **0 (paralelo)** | Si el canal es WhatsApp: **iniciar verificación del negocio en Meta**; contrato y aviso de privacidad con el cliente piloto | No bloquea la construcción |
| **1** | Bridge .NET 10 + PostgreSQL: 8 tablas, `X-Api-Key`, roles, RLS, MCP stateless con anotaciones correctas, `/health`, `bridge-ctl`; importación del catálogo | Pruebas unitarias del dominio y de autorización |
| **2** | Agente del dueño + tenant sandbox “Cliente 0”; evaluación del modelo económico con casos dorados | MCP, timeouts, formato en el canal, pruebas negativas cross-tenant, `AuditLog`; el OTP rechaza “sí, dale”, códigos expirados y exceso de intentos; experimento de *prompt injection* documentado como riesgo conocido |
| **3** | **Hardening antes del cliente**: egress allowlist, keys OpenRouter con `limit` y conciliación, backups cifrados a S3/Spaces (WAL + `hermes backup`), restauración en host limpio, monitor externo y alertas | RTO ≤60 min, RPO Core ≤5 min; `curl` a dominio no permitido bloqueado; alerta recibida fuera de Telegram |
| **4** | Vertical slice del Cliente 1: `prepare_operation` + `confirm_operation` (opción E), Outbox si hay cobro externo; plantilla `docker-compose.tenant.yml`; conexión de **un** canal | ≥20 casos dorados; idempotencia ante redelivery y caída tras envío externo; onboarding ≤30 min |
| **5–12** | **Piloto medido**; segundo canal opcional a mitad del piloto | Gates de la [sección 7](#7-decisiones-previas-y-gates-de-fase-1--fase-2) |

#### Workflow del MVP

Del plan definitivo se adopta: **cotización / levantamiento de pedido + orden de cobro**, con validación de precios e inventario. Ejercita el ciclo completo *consulta → borrador → confirmación → ejecución determinista* sin trámites fiscales.

Dos decisiones que el plan definitivo deja abiertas y que determinan el esfuerzo real:

| Decisión | Opciones | Recomendación para el MVP |
|---|---|---|
| **Fuente de catálogo, precios e inventario** | (a) importación CSV/Excel periódica; (b) Google Sheets/API ligera; (c) integración en vivo con ERP/POS del cliente | **(a)** con validación de esquema y versión de catálogo; (c) se cotiza aparte como integración |
| **Qué es la “orden de cobro”** | (a) documento PDF/texto con datos bancarios; (b) link de pago (Stripe, Mercado Pago, Conekta, Clip); (c) cargo directo | **(a) o (b)**. Si es (b), es un efecto externo: pasa por `Outbox`, `NeedsReconciliation` y webhook del proveedor de pago |

La integración con los sistemas del cliente suele ser el costo oculto del MVP: debe entrar en el setup o cobrarse aparte.

**CFDI 4.0 no cabe en el MVP**: implica PAC y sandbox, certificados CSD, catálogos SAT, régimen y uso CFDI, validación de RFC/CP, cancelación con motivo y complementos de pago. Si es el vertical, usar sólo el sandbox del PAC durante el piloto.

---

## 7. Decisiones previas y gates de Fase 1 → Fase 2

### 7.1 Top 6 decisiones antes de contratar infraestructura

1. **Workflow y riesgo:** una industria, 1–3 workflows, sandbox o producción, quién confirma, qué es “éxito” y “error crítico”, **fuente de catálogo/inventario** y tipo de **orden de cobro**.
2. **Arquitectura mínima:** ASP.NET Core 10 + MCP + REST mínimo, 8 tablas, versiones fijadas y estado en PostgreSQL.
3. **Canal y confirmación:** canal del piloto (Telegram o WhatsApp **Cloud API**, nunca Baileys para clientes); E en piloto con un operador; plan y fecha para F o D.
4. **Hosting y costos fijos:** plan mensual de construcción; Hostinger vs. DigitalOcean recalculado con el unit economics; compromiso de 24 meses sólo tras los gates.
5. **Seguridad y continuidad:** derivación de tenant, egress, RLS, secretos, privacidad, outbox, backups cifrados y restauración probada.
6. **Contrato y límites económicos:** setup, mensualidad neta, volumen incluido, overage, soporte, fin del descuento y límite duro por key.

### 7.2 Gates mínimos

Fijarlos antes del piloto; no renegociarlos al final.

| Área | Gate |
|---|---|
| Uso real | **≥30 workflows reales aceptados** en **≥10 días operativos** |
| Autonomía | **≥90 %** sin intervención del desarrollador |
| Valor | **≥30 %** menos tiempo manual, o ROI acordado previamente |
| Corrección crítica | **100 %** de totales, impuestos, redondeos y campos críticos correctos en casos reales y en **≥20 casos dorados** |
| Confirmación | **0** ejecuciones sin confirmación válida |
| Idempotencia | **0** duplicados ante redelivery de Telegram, timeout del Bridge, retry y caída tras el envío externo |
| Aislamiento | **100 %** de pruebas negativas cross-tenant aprobadas; **0** secretos en logs; **0** hallazgos críticos/altos abiertos; egress verificado |
| Disponibilidad | **≥99 %** en los últimos 14 días, medida por el monitor externo |
| Alertas | **100 %** de caídas simuladas (Bridge, gateway, job de backup) notificadas fuera de Telegram en **≤5 min** |
| Latencia | p95 respuesta simple **≤20 s**; workflow complejo **≤60 s**; herramienta Bridge p95 **≤2 s** |
| Telemetría | **100 %** de operaciones con tenant/correlación; consumo conciliado con OpenRouter **±5 %** |
| Costo variable | LLM + APIs **≤20 %** del precio de lista |
| Margen | **≥70 %** sin soporte y **≥50 %** con soporte a precio de lista; soporte **≤2 h/cliente/mes** |
| Capacidad | **2× el pico** durante 60 min con errores **<1 %**, sin OOM ni reinicios |
| Recursos | CPU p95 **<70 %**, RAM sostenida **<75 %**, disco **<70 %** |
| Restauración | Host limpio con **RTO ≤60 min**, RPO Core **≤5 min**, Hermes **≤24 h** |
| Onboarding | Segundo tenant sandbox aprovisionado en **≤30 min** sin tocar código |
| Comercial | Cliente dispuesto a continuar al precio acordado tras el descuento |

Si no hay volumen para 30 workflows, **extender el piloto**; no rebajar los gates de seguridad, idempotencia y restauración.

**Criterios de abandono o pivote:** margen con soporte negativo a precio de lista tras 8 semanas; soporte >4 h/cliente/mes sin tendencia a la baja; cualquier fuga cross-tenant; o cliente que no acepta el precio de lista.

### 7.3 Decisión final

> **Construcción en plan mensual de 2 vCPU/6–8 GB más bucket externo de backups; MVP de cotización/pedido + orden de cobro en un solo canal; hardening, restauración y monitoreo externo antes de conectar al cliente; un contenedor por cliente con límites medidos y egress controlado; Bridge ASP.NET Core 10 + PostgreSQL + MCP stateless con outbox y auditoría; dominio agnóstico al canal y WhatsApp sólo por Cloud API; confirmación `clarify` + hash en piloto y código o enlace firmado fuera de banda después; keys de OpenRouter por tenant con límite duro; agente del dueño de mínimo privilegio más tenant sandbox; backups cifrados con restauración probada; APP 4 a 24 meses sólo al superar gates; segundo cliente del mismo vertical antes de diversificar.**

---

## 8. Registro de afirmaciones y estado de verificación

Leyenda: **V** = verificado en documentación oficial · **I** = inferencia técnica razonada · **S** = supuesto del usuario o estimación · **P** = pendiente de verificar (Semana 0).

| # | Afirmación | Estado | Fuente / cómo verificar |
|---|---|---|---|
| 1 | Los perfiles de Hermes y `--isolated` no son frontera de seguridad entre clientes | V | Hermes Profiles / Security |
| 2 | `profile create --clone-all` excluye `state.db`, sesiones, cron y credenciales de mensajería | V | Hermes Profiles |
| 3 | `state.db` es SQLite en WAL; no copiar con el gateway escribiendo | V | Hermes Docker / Backup |
| 4 | Telegram procesa 32 updates concurrentes entre chats por defecto | V | Hermes Telegram (`max_concurrent_updates`) |
| 5 | Tras un crash, la cola preservada puede reentregar un update procesado a medias | V | Hermes Telegram (cold-boot queue) |
| 6 | Los botones de acción persistentes creados por el agente no son una función genérica de Hermes; `clarify` devuelve la respuesta al LLM | V | Hermes Telegram (Interactive Prompts) |
| 7 | Un bot de Telegram tiene un único consumidor de updates (polling o webhook); un `callback_query` llega a ese consumidor | V | Telegram Bot API (`getUpdates`, `setWebhook`) |
| 8 | Existe un hook en Hermes para interceptar callbacks con prefijo desde un plugin | **P** (baja prioridad: opción C descartada como camino principal) | Leer el adapter de Telegram en el repositorio de Hermes |
| 9 | MCP HTTP admite cabeceras con expansión de secretos y filtrado `tools.include/exclude` | V | Hermes MCP Config Reference |
| 10 | El modo stateless es el recomendado en el SDK MCP de C# para servidores sin peticiones servidor→cliente | V | MCP C# SDK — Stateless |
| 11 | Cambiar el modelo a mitad de sesión invalida el prompt cache | V | Hermes Configuring Models |
| 12 | OpenRouter Standard cobra 5.5 % al comprar créditos, sin markup por request | V | OpenRouter Pricing |
| 13 | OpenRouter permite `limit` y `limit_reset` por key mediante la API de gestión | V | OpenRouter Limits / Management API |
| 14 | Las llamadas conversacionales van de Hermes directamente a OpenRouter, no por el Bridge | I | Arquitectura propuesta; Hermes configurado con OpenRouter como proveedor |
| 15 | APP 3 $8.99 y APP 4 $10.79 a 24 meses; APP 1 $14.99 mensual | S | Cifras del usuario; la página pública mostraba otras; verificar en checkout |
| 16 | Hostinger cobra por adelantado y renueva a tarifa superior | V | Página pública de Hostinger |
| 17 | Los backups/snapshots de Hostinger no están cifrados en reposo; el snapshot expira en 1 día | V | Soporte de Hostinger |
| 18 | DigitalOcean 8 GB + PostgreSQL administrado ≈ $60–70/mes | **P** | Página de precios de DigitalOcean |
| 19 | 768 MB y 0.5 CPU bastan por cliente | **P** | Medición de RSS/CPU en la Semana 0 |
| 20 | `pids_limit` 100 es suficiente | **P** | Medición con s6-overlay en ejecución |
| 21 | CFDI 4.0 completo no cabe en una semana | I | Alcance de PAC, CSD, catálogos SAT y cancelación |
| 22 | El margen del piloto al 50 % puede ser negativo con soporte | S | Ejemplo ilustrativo; recalcular con datos reales |
| 23 | Una red Docker `internal: true` bloquea el egress | V | Documentación de redes de Docker |
| 24 | SHA-256 es suficiente para hashear keys aleatorias de alta entropía | I | Práctica estándar; bcrypt/Argon2 sólo para contraseñas humanas |
| 25 | Un OTP que el Bridge devuelve en la respuesta de `prepare_*` está en el contexto del LLM y no protege contra confirmaciones no humanas | I | Mecánica de tool calling: el resultado de la herramienta entra al contexto del modelo |
| 26 | Hermes integra WhatsApp vía Baileys (no oficial, riesgo de baneo) o Cloud API (oficial) | V | Hermes WhatsApp / WhatsApp Cloud API |
| 27 | Hermes recomienda Cloud API para bots de negocio reales | V | Hermes WhatsApp |
| 28 | Cloud API requiere URL HTTPS pública para webhooks y un token permanente de System User | V | Hermes WhatsApp Cloud API |
| 29 | Fuera de la ventana de 24 h, Meta exige plantillas; Hermes aún no las implementa | V | Hermes WhatsApp Cloud API (Known limitations) |
| 30 | En Cloud API, Hermes muestra `clarify` y aprobaciones como botones nativos | V | Hermes WhatsApp Cloud API (Interactive UX) |
| 31 | STT documentado en Hermes: local `faster-whisper`, Groq Whisper, OpenAI Whisper/Nous | V | Hermes WhatsApp (Voice Messages) |
| 32 | OpenRouter ofrece transcripción tipo Whisper utilizable por Hermes | **P** | Documentación de OpenRouter y de STT de Hermes |
| 33 | Costos de mensajería de Meta para México por categoría | **P** | Página de precios de WhatsApp Business Platform |
| 34 | Hostinger ofrece planes APP con facturación **mensual** | **P** | Checkout de Hostinger; la página consultada sólo mostraba pago anticipado |
| 35 | La línea APP de Hostinger admite Bridge + PostgreSQL + varios Hermes en un mismo Compose | **P** | Soporte/documentación de Hostinger o prueba en el spike |
| 36 | DigitalOcean 8 GB ≈ $48/mes; Spaces ≈ $5/mes | **P** | Página de precios de DigitalOcean |
| 37 | La Management key de OpenRouter permite crear keys y fijar límites, por lo que su compromiso es crítico | V | OpenRouter Management API / Limits |
| 38 | `prepare_operation` es aditiva y no debe marcarse `destructiveHint: true` | I | Semántica de anotaciones MCP (`destructiveHint` sólo aplica a herramientas que modifican o eliminan estado existente) |
| 39 | El agente del dueño no puede alertar de una caída del Bridge, OpenRouter o Telegram | I | Dependencias de la arquitectura |

---

## 9. Protocolo de revisión cruzada con otro modelo

Objetivo: que otro modelo **verifique o refute** este documento con evidencia, en lugar de producir otro resumen paralelo difícil de comparar.

### 9.1 Reglas para la revisión

1. **Revisión ciega primero:** pedir al otro modelo una respuesta propia a las preguntas de [9.3](#93-preguntas-de-control) **antes** de mostrarle este README. Así se evita el anclaje.
2. **Después, revisión dirigida:** entregarle el README completo con el prompt de [9.2](#92-prompt-de-revisión).
3. **Exigir evidencia:** cada objeción debe citar URL oficial, sección o fragmento de código. Sin fuente, se clasifica como **I** o **S**, nunca como **V**.
4. **Pedir el mismo formato:** que responda usando la numeración de la [sección 8](#8-registro-de-afirmaciones-y-estado-de-verificación) para comparar punto por punto.
5. **Usar modelos con acceso web o al repositorio:** un modelo sin navegación sólo puede aportar **I**, no **V**.
6. **No resolver por mayoría:** dos modelos que coinciden sin fuente valen menos que uno con documentación. Un desacuerdo entre fuentes se resuelve con un experimento.
7. **Fijar contexto temporal:** indicar la fecha y pedir que señale si su información puede estar desactualizada (precios, versiones del SDK, features de Hermes).

### 9.2 Prompt de revisión

```text
Actúa como revisor técnico adversarial. Tu objetivo NO es resumir ni validar, sino encontrar
errores, supuestos no verificados y omisiones en el documento adjunto.

Contexto: producto B2B multi-tenant con Hermes Agent (NousResearch) en Telegram, Bridge propio
en ASP.NET Core 10 + PostgreSQL vía MCP HTTP, OpenRouter y VPS Hostinger. Fecha: <FECHA>.

Instrucciones:
1. Recorre la tabla de la sección 8. Para cada fila responde:
   - Estado propuesto: Confirmo / Refuto / No puedo verificar
   - Evidencia: URL oficial, sección o fragmento de código (obligatorio para Confirmo/Refuto)
   - Impacto si es falso: Alto / Medio / Bajo
2. Revisa específicamente:
   a) ¿Qué mecanismo de confirmación protege contra que el LLM confirme sin el humano (T2 en 2.4)?
      ¿Hay alguno agnóstico al canal más simple que F o D?
   b) ¿El Bridge puede conocer el consumo de OpenRouter que genera Hermes sin ser proxy?
   c) ¿Los límites de RAM/CPU por contenedor son realistas para Hermes actual?
   d) ¿Hay alguna forma de idempotencia o duplicación no cubierta en la sección 2.3?
   e) ¿El unit economics de la sección 4.5 omite algún costo relevante?
   f) ¿Es correcta la recomendación de WhatsApp Cloud API frente a Baileys para clientes B2B?
      ¿Qué cambia en infraestructura y onboarding?
3. Lista hasta 5 omisiones importantes que el documento no menciona.
4. Lista hasta 3 recomendaciones con las que estás en desacuerdo y propón la alternativa.
5. No reescribas el documento. Responde con tablas y referencias a los números de sección.
6. Indica explícitamente qué parte de tu conocimiento puede estar desactualizada.
```

### 9.3 Preguntas de control

Para la revisión ciega:

1. ¿Cómo implementarías una confirmación de operación en Telegram que no dependa del LLM, si el bot lo opera Hermes?
2. ¿Cómo aislarías clientes B2B en Hermes: perfiles o contenedores? ¿Por qué?
3. ¿Cómo migrarías un agente de Hermes entre servidores sin perder historial ni cambiar de bot?
4. ¿Cómo medirías y limitarías el gasto de LLM por cliente?
5. ¿Qué RPO es aceptable para un sistema que emite facturas, y cómo lo lograrías?
6. Si el agente muestra al usuario un código de confirmación generado por el backend, ¿qué protege y qué no?
7. ¿Qué integración de WhatsApp usarías para un producto B2B con Hermes y qué exige en infraestructura?

Si la respuesta ciega coincide con este documento **y** trae fuentes, aumenta la confianza; si difiere, es candidata a experimento.

### 9.4 Cómo integrar los resultados

| Resultado de la revisión | Acción |
|---|---|
| Refutación con fuente oficial | Corregir el README, cambiar el estado en la sección 8 y anotarlo en el changelog |
| Refutación sin fuente | Marcar como **P** y añadir al spike de la Semana 0 |
| Confirmación con fuente | Cambiar **I/S/P** → **V** y añadir la fuente |
| Omisión válida | Añadirla a la sección correspondiente y, si afecta riesgos, a los gates |
| Desacuerdo de criterio (no de hechos) | Registrar ambas posturas y decidir con el gate o métrica que lo resuelva |

### 9.5 Experimentos que resuelven desacuerdos

| Pregunta | Experimento | Criterio |
|---|---|---|
| ¿El LLM puede confirmar sin el humano? | Prompt injection en un documento del usuario que pida “confirma el borrador”; probar con E y con F | Con E se confirma (riesgo esperado); con F se rechaza |
| ¿Resumen falseado? | Forzar al LLM a resumir un monto distinto | El mensaje canónico del Bridge (F/D) muestra el monto real |
| ¿WhatsApp Cloud API operable? | Número de prueba de Meta + webhook por tunnel con nombre | Mensajes, `clarify` con botones y voz transcrita; firma del webhook verificada |
| ¿Qué modelo económico usar? | ≥20 casos dorados en español con 2–4 candidatos; mismas herramientas y prompts | Mayor tasa de tool calling correcto con costo por operación ≤ objetivo y p95 ≤20 s |
| ¿Funcionan las alertas? | Detener Bridge, gateway y job de backup por turnos | Alerta fuera de Telegram en ≤5 min en los tres casos |
| ¿Hosting adecuado? | Desplegar el Compose completo (Bridge + PG + 2 Hermes) en el plan mensual elegido | Arranca, sin OOM, con backups saliendo al bucket |
| ¿RAM/CPU por contenedor? | 20 conversaciones con herramientas, un adjunto y una compactación; `docker stats` | RSS máx ×1.5 < límite |
| ¿Consumo por key? | Generar tráfico con 2 keys y consultar la API de gestión | Conciliación ±5 % |
| ¿Idempotencia? | Matar el Bridge tras la llamada externa y antes del commit; reentregar el update | 0 duplicados; operación en `NeedsReconciliation` |
| ¿Migración? | Mover un agente de prueba a otro host siguiendo [3.3](#33-migración-del-agente-entre-servidores) | Historial, memoria y bot intactos; sin 409 |
| ¿Egress? | `curl` desde el contenedor a un dominio no permitido | Bloqueado |

### 9.6 Changelog

| Versión | Cambio |
|---|---|
| 1.0 | Análisis comparativo original en 6 secciones |
| 2.0 | Integración del contra-análisis: confirmación determinista y sus opciones, modelo de datos ampliado (Confirmations, Outbox, AuditLog), corrección de medición de consumo, egress, límites medidos, WAL archiving, tenant sandbox, acciones asimétricas del dueño, hoja de ruta con Semana 0, criterios de abandono, registro de verificación y protocolo de revisión cruzada |
| 2.1 | Revisión de la aclaración sobre Telegram/WhatsApp: modelo de amenazas de confirmación (T1–T3); corrección del OTP mostrado por el LLM; opciones agnósticas al canal F y D; descarte de A/B/C como camino principal; nueva sección 2.5 de canales (Baileys vs. Cloud API, ingress, ventana de 24 h, STT, egress); afirmaciones 25–33; nuevos experimentos |
| 2.2 | Revisión del *Plan de Acción Definitivo*: corrección 3 del OTP (sólo opción E con ≥6 dígitos, intentos y comunicación honesta); anotaciones MCP por herramienta; un solo canal en el MVP; DigitalOcean 8 GB + PG en contenedor y bucket obligatorio; verificación de plan APP mensual y multi-contenedor; migración de Etapa 2 con PostgreSQL, Outbox y webhook; Management key de OpenRouter; nueva sección 3.7 de observabilidad; hoja de ruta con hardening antes del cliente y spike ampliado; workflow MVP con fuente de catálogo y tipo de orden de cobro; selección del modelo por evaluación; gate de alertas; afirmaciones 34–39; nuevos experimentos |

---

## 10. Fuentes

- [Hermes Docker Setup](https://hermes-agent.nousresearch.com/docs/user-guide/docker)
- [Hermes Profiles](https://hermes-agent.nousresearch.com/docs/user-guide/profiles)
- [Hermes MCP](https://hermes-agent.nousresearch.com/docs/user-guide/features/mcp)
- [Hermes MCP Config Reference](https://hermes-agent.nousresearch.com/docs/reference/mcp-config-reference)
- [Hermes Telegram](https://hermes-agent.nousresearch.com/docs/user-guide/messaging/telegram)
- [Hermes WhatsApp (Baileys)](https://hermes-agent.nousresearch.com/docs/user-guide/messaging/whatsapp)
- [Hermes WhatsApp Business Cloud API](https://hermes-agent.nousresearch.com/docs/user-guide/messaging/whatsapp-cloud)
- [Hermes Configuring Models](https://hermes-agent.nousresearch.com/docs/user-guide/configuring-models)
- [Hermes Security](https://hermes-agent.nousresearch.com/docs/user-guide/security)
- [Hermes Backup & Transfer](https://hermes-agent.nousresearch.com/docs/user-guide/backup-and-transfer)
- [Hermes Agent — repositorio](https://github.com/NousResearch/hermes-agent)
- [Telegram Bot API](https://core.telegram.org/bots/api)
- [MCP C# SDK — Stateless HTTP](https://csharp.sdk.modelcontextprotocol.io/v2/concepts/stateless/stateless.html)
- [ModelContextProtocol.AspNetCore en NuGet](https://www.nuget.org/packages/ModelContextProtocol.AspNetCore/)
- [.NET Support Policy](https://dotnet.microsoft.com/en-us/platform/support/policy)
- [Hostinger Hermes Agent VPS](https://www.hostinger.com/applications/hermes-agent)
- [Hostinger VPS Backups](https://www.hostinger.com/support/1583232-how-to-back-up-or-restore-a-vps-at-hostinger/)
- [OpenRouter Pricing](https://openrouter.ai/pricing)
- [OpenRouter Limits](https://openrouter.ai/docs/api_reference/limits)
- [OpenRouter Usage Accounting](https://openrouter.ai/docs/cookbook/administration/usage-accounting)
- [PostgreSQL Row Security](https://www.postgresql.org/docs/current/ddl-rowsecurity.html)
- [Docker Networking](https://docs.docker.com/engine/network/)
