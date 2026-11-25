# Plan de arranque — Núcleo propio + Hermes como capa de usuario

- **Fecha:** 24 de noviembre de 2026
- **Propósito:** plan simple y accionable para empezar. Es **complementario** al [README.md](README.md), que queda como documento de referencia.
- **Para comparar:** la [sección 9](#9-plantilla-para-comparar-con-otros-planes) define criterios y preguntas para comparar este plan con los de otros modelos.

---

## 1. Idea central

```text
Usuario (Telegram) → Hermes (conversa) → MCP → NÚCLEO PROPIO (.NET 10 + PostgreSQL)
                                                 ├─ Clientes, API keys, permisos, cuotas
                                                 ├─ Pedidos, cobros, reglas del negocio
                                                 └─ Herramientas del dueño (consultas y control)
```

1. **El producto es el núcleo.** Hermes es sólo la interfaz conversacional y podría reemplazarse.
2. **El núcleo debe funcionar y probarse sin Hermes** (tests y Swagger). Hermes se conecta al final, como un cliente más, vía MCP.
3. **Hermes nunca decide dinero, permisos ni tenant.** Interpreta lenguaje y llama herramientas; el núcleo valida, calcula y ejecuta.
4. **El núcleo administrativo de los clientes y el del negocio del dueño son el mismo sistema**, con roles distintos (`TenantAgent` y `OwnerAdmin`).

---

## 2. Regla para decidir qué hacer

> Si algo **no es necesario para que un flujo funcione de punta a punta con un cliente ficticio**, espera.

---

## 3. Fases

| Paso | Duración aprox. | Dónde | Costo | Resultado |
|---|---|---|---|---|
| 0. Definir el caso | 1 día | Papel | $0 | Una página con el flujo y 5 conversaciones |
| 1. Conocer Hermes | 1 día | PC local | ≤ $10 en OpenRouter | Hermes local respondiendo en Telegram |
| 2. Núcleo mínimo | 1–2 semanas | PC local | $0 | Flujo completo probado con tests y con Hermes |
| 3. Agente del dueño | 2–3 días | PC local | $0 | Consultas del negocio desde Telegram |
| 4. Preparar cliente real | 1–2 semanas | VPS mensual | VPS + bucket | Cliente piloto conectado con respaldo |

---

## 4. Paso 0 — Definir el caso (sin código)

Entregable: **una sola página** con:

| Elemento | Ejemplo |
|---|---|
| Cliente o giro | Distribuidora de abarrotes / refaccionaria / el giro que mejor conozcas |
| Flujo único | Cotizar y levantar un pedido |
| Usuario | Quién escribe al bot (dueño del negocio, vendedor) |
| Fuente de precios | CSV exportado de su sistema o Excel |
| Resultado del flujo | Pedido registrado + resumen para cobrar |
| 5 conversaciones | Escritas como las escribiría un usuario real, incluida una ambigua y una con error |

Criterio de terminado: alguien que no conoce el proyecto entiende qué hace el bot leyendo la página.

---

## 5. Paso 1 — Conocer Hermes (local)

- Hermes en Docker en tu PC, con un bot de Telegram tuyo (`@BotFather`).
- OpenRouter con una key con **límite de $10**.
- Modelo económico; sin navegador, terminal ni subagentes.
- Probar las 5 conversaciones del Paso 0 *sin* herramientas, sólo para ver cómo responde.

Criterio de terminado: entiendes dónde viven `config.yaml`, `.env`, `SOUL.md`, memorias y logs, y cómo reiniciar el gateway.

---

## 6. Paso 2 — Núcleo mínimo en .NET

### 6.1 Tablas

| Tabla | Para qué |
|---|---|
| `Tenants` | Cliente, estado (`Active`/`Paused`), cuota |
| `ApiKeys` | Hash SHA-256 de la key → `TenantId`, `Role` (`TenantAgent`/`OwnerAdmin`) |
| `Products` | Catálogo importado desde CSV, con `TenantId` |
| `Drafts` | Borrador del pedido: líneas, totales calculados en C#, `Version`, `Hash`, `ExpiresAt` |
| `Operations` | Pedido confirmado; único `(TenantId, IdempotencyKey)` |

### 6.2 Herramientas MCP

| Herramienta | Tipo | Qué hace |
|---|---|---|
| `get_catalog` | Lectura | Busca productos y precios del tenant |
| `prepare_order` | Escritura aditiva | Valida, calcula totales y guarda un borrador; devuelve resumen canónico + código de verificación |
| `confirm_order` | Escritura | Exige `draft_id` + código; verifica expiración, versión e idempotencia; registra el pedido |

### 6.3 Reglas mínimas

- El `TenantId` sale **siempre** de la `X-Api-Key`, nunca de lo que envía el LLM.
- Totales e impuestos se calculan en C#, nunca en el LLM.
- “Sí, dale” sin código no confirma nada.
- Confirmar dos veces el mismo borrador no crea dos pedidos.
- El código de verificación evita confirmar un borrador equivocado o vencido, **pero no protege contra un LLM que lo reutilice**. Es aceptable sólo para el piloto (ver README 2.4).

### 6.4 Tests obligatorios

1. Totales y redondeos correctos en 10 casos.
2. Un tenant no puede ver ni confirmar datos de otro.
3. Doble confirmación → un solo pedido.
4. Borrador expirado o código incorrecto → rechazo.
5. Key revocada o tenant pausado → rechazo.

### 6.5 Conexión con Hermes

- MCP HTTP stateless en ASP.NET Core (`ModelContextProtocol.AspNetCore`).
- Hermes local con `mcp_servers` apuntando al núcleo y la key en `.env`.
- Ejecutar las 5 conversaciones del Paso 0 con herramientas.

Criterio de terminado: las 5 conversaciones terminan en el resultado esperado y los 5 tests pasan.

---

## 7. Paso 3 — Agente del dueño

- Segundo contenedor Hermes, **otro bot**, allowlist con tu usuario de Telegram.
- Misma API del núcleo con una key de rol `OwnerAdmin`.
- Sólo dos herramientas de lectura al inicio:
  - `get_daily_orders`: pedidos del día por cliente.
  - `get_usage`: gasto por cliente (conciliado con OpenRouter cuando exista).
- Pausar clientes se hace al principio con un comando o endpoint directo (`bridge-ctl`), no con el agente.

Criterio de terminado: desde tu teléfono ves los pedidos del día del cliente ficticio, y tu agente no puede ejecutar operaciones de clientes.

---

## 8. Paso 4 — Preparar al cliente real

Sólo cuando los pasos 0–3 funcionen:

| Tema | Qué hacer | Referencia |
|---|---|---|
| Servidor | VPS **mensual** 2 vCPU / 6–8 GB; un contenedor Hermes por cliente | README 3.1–3.2 |
| Datos | Añadir `Confirmations`, `Outbox`, `AuditLog`, `UsageLogs` | README 2.3 |
| Respaldo | Backups cifrados a bucket externo + prueba de restauración | README 3.6 |
| Red | Sólo salidas a Telegram/OpenRouter; nada publicado | README 3.4 |
| Gasto | Una key de OpenRouter por cliente con límite mensual | README 4.3 |
| Monitoreo | Monitor externo con alertas fuera de Telegram | README 3.7 |
| Comercial | Precio, cuota incluida, fin del descuento y aviso de privacidad | README 4.5 |
| Validación | Medir con los gates antes de comprometer más | README 7.2 |

### Qué se pospone explícitamente

- Hostinger a 24 meses y migración entre servidores.
- WhatsApp (después, y sólo por Cloud API).
- Confirmación fuera de banda (opciones F y D).
- Segundo giro comercial.
- Modelo potente en el núcleo para extracción compleja.

---

## 9. Plantilla para comparar con otros planes

### 9.1 Criterios

| Criterio | Este plan | Plan B | Plan C |
|---|---|---|---|
| Tiempo hasta el primer flujo completo | ≈2–3 semanas | | |
| Gasto antes de tener cliente | ≤ $10 | | |
| ¿El núcleo se prueba sin Hermes? | Sí | | |
| ¿Quién calcula dinero y decide tenant? | Núcleo | | |
| Compromiso de infraestructura inicial | Ninguno (PC local) | | |
| Número de tablas al inicio | 5 | | |
| Número de herramientas MCP al inicio | 3 + 2 del dueño | | |
| Canales al inicio | 1 (Telegram) | | |
| Protección de confirmación en piloto | Código ligado al borrador (sin protección frente al LLM) | | |
| Momento de backups y monitoreo | Antes del cliente real | | |
| Qué se pospone explícitamente | Sección 8 | | |
| Criterio de terminado por paso | Sí | | |

### 9.2 Preguntas para el otro modelo

1. ¿Qué construirías primero: el núcleo o la integración con Hermes? ¿Por qué?
2. ¿Qué es lo mínimo que debe tener el núcleo para un primer flujo de pedido?
3. ¿Qué pospondrías explícitamente hasta tener un cliente pagando?
4. ¿Cómo evitarías que el LLM confirme pedidos o decida el tenant?
5. ¿Cuándo contratarías el servidor y con qué compromiso?
6. ¿Qué criterio usarías para dar cada paso por terminado?

### 9.3 Cómo decidir entre planes

- Preferir el plan con **menos piezas hasta el primer flujo completo**, siempre que mantenga dinero y tenant en el núcleo.
- Si otro plan propone algo que este pospone, preguntar: *¿hace falta para el cliente ficticio?* Si no, se pospone.
- Si otro plan contradice un hecho (por ejemplo, sobre Hermes, Telegram u OpenRouter), verificarlo con la sección 8 del README antes de cambiar nada.
