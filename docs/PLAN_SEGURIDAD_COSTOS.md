# Plan de mejoras — seguridad de costo de tokens y cuotas por tenant

**Estado:** propuesta aprobada en diseño (2026-11-26), pendiente de implementación.
**Contexto:** el agente público de cada tenant atiende mensajes abiertos por WhatsApp. El riesgo principal no es el contenido off-topic (barato) sino el VOLUMEN de mensajes: un remitente insistente o un bot puede inflar el gasto de tokens. La defensa correcta es determinística y ocurre ANTES de invocar el LLM.

## Decisión de moneda

Los costos internos (tokens LLM vía OpenRouter, mensajería de Meta) se incurren en USD; la cuota de control (`monthly_quota_usd`) permanece en USD porque el freno debe medir en la misma moneda que el gasto. Los precios cliente-facing (cotizaciones, tarifas, reportes para el negocio) permanecen en MXN. Regla: **cada variable en la moneda de quien la paga**.

---

## Mejora 1 — Rate limiting determinístico en el gateway del agente

### Objetivo
Ningún mensaje excedente invoca al LLM. El filtro es código, no prompt.

### Diseño

**1. Rate limit por remitente** (número de teléfono WhatsApp):
- Ventana deslizante: máximo `N` mensajes por minuto por remitente (propuesta inicial: 10/min) y `M` por hora (propuesta: 60/h).
- Implementación: contador en memoria o en BD del lado del gateway del agente, ANTES de construir el contexto del LLM.
- Mensajes excedentes: se descartan silenciosamente. Opcionalmente, la PRIMERA vez que un remitente excede el límite se le responde una vez ("recibimos muchos mensajes seguidos; te respondemos en unos minutos") — nunca más de una notificación por ventana, para no gastar en el abusador.
- Valores configurables por tenant en su configuración (no hardcodeados).

**2. Circuit breaker por tenant** (volumen agregado):
- Si el total de mensajes entrantes del tenant supera `X` por hora (propuesta: 300/h), el agente entra en pausa: no invoca LLM, acumula mensajes, y dispara alerta a OwnerAdmin (ver Mejora 2.3).
- Requiere reactivación manual del OwnerAdmin o auto-reset al cerrarse la ventana + revisión — decisión de implementación: auto-reset con alerta, porque el piloto no puede depender de que Gustavo esté despierto.

**3. Dedupe de webhooks**: Meta reenvía webhooks si no se confirma a tiempo; el gateway debe deduplicar por `message_id` de Meta para no procesar el mismo mensaje dos veces (doble gasto).

### Dónde vive
En el contenedor del agente Hermes / su capa de webhook de WhatsApp, no en el Core Bridge. El Core sigue siendo narrow-waist; esto es defensa de borde del canal de entrada.

### Verificación
- Prueba con script que dispara 50 mensajes simulados del mismo remitente: sólo los primeros `N` invocan LLM; el resto se descarta con contador visible en logs.
- Prueba de circuit breaker con volumen agregado simulado.
- Prueba de dedupe reenviando el mismo webhook dos veces.

---

## Mejora 2 — Enforcement de cuota mensual por tenant + alertas a OwnerAdmin

### Objetivo
`monthly_quota_usd` deja de ser un dato decorativo: el gasto real se acumula por tenant y al llegar a umbrales se actúa.

### Diseño

**2.1 Medición del consumo**
- Cada invocación al LLM registra tokens/costo en `platform.info_usage_logs` (la tabla ya existe) con `tenant_id` derivado del agente que consume.
- Costo estimado por llamada a partir del modelo usado y precio público de OpenRouter; no necesita ser exacto al centavo — es un freno, no una factura.

**2.2 Umbrales de enforcement** (porcentajes de `monthly_quota_usd`, configurables):
| Umbral | Acción |
|---|---|
| 80% | Alerta a OwnerAdmin (sin interrumpir servicio) |
| 100% | El agente público del tenant entra en pausa controlada: responde plantilla fija de cortesía sin LLM ("estamos teniendo alta demanda, un integrante te contactará") + alerta urgente a OwnerAdmin |
| Reactivación | Manual por OwnerAdmin tras revisar, o al reiniciar el ciclo mensual |

**2.3 Canal de alertas a OwnerAdmin**
- Primera versión: las alertas se registran en tabla `platform` (`info_owner_alerts` o similar) y se consultan con una herramienta owner (`get_owner_alerts`); además se imprimen a log del gateway.
- Versión piloto recomendada: envío directo a WhatsApp/Telegram de Gustavo vía el mismo canal del gateway cuando exista — porque una alerta que hay que ir a consultar no alerta. **Decisión tomada en diseño: la alerta debe ser PUSH, no pull.**
- Contenido mínimo de alerta: tenant afectado, causa (umbral/circuit breaker), consumo acumulado, timestamp, qué hacer para reactivar.

**2.4 Reinicio de ciclo**
- El consumo se acumula por mes calendario (UTC o zona del negocio — decisión: zona del negocio, consistente con reportes). Al cruzar de mes, el contador reinicia solo y los agentes pausados por cuota se reactivan automáticamente con alerta informativa.

### Verificación
- Test con cuota de $0.01 USD y tráfico simulado: el enforcement dispara exactamente en los umbrales.
- Test de reinicio de ciclo con reloj controlado (TimeProvider).
- Verificación de que la alerta llega al canal configurado.

---

## Orden de implementación propuesto

1. **Junto con el alta de WhatsApp/Meta** (es el mismo punto de entrada): rate limit por remitente + dedupe de webhooks.
2. Circuit breaker por tenant + alertas push a OwnerAdmin.
3. Enforcement de cuota mensual (requiere medición de costo por llamada; independiente de WhatsApp, puede probarse antes).
4. Refinamiento de SOUL público/comitiva con los alcances de tema acordados.

Ninguna de estas piezas expone nuevos endpoints públicos ni cambia el modelo de roles; son defensas internas. No dependen de los datos reales de la banda — pueden construirse en paralelo a la espera del intake.

---

## Apéndice — Spike A1: fuente de verdad de consumo en OpenRouter (30-nov-2026)

**Contexto:** los agentes llaman a OpenRouter directo, sin pasar por el Core — el Core no ve tokens hoy. Resultado del spike sobre la API de OpenRouter:

| Endpoint | Auth | Qué da |
|---|---|---|
| `GET /api/v1/key` | la propia key del agente | `usage_monthly` en USD de ESA key + `limit`/`limit_remaining` — autoreporte |
| `GET /api/v1/activity` | **management key** (tipo especial, se crea en el dashboard) | tokens prompt/completion/reasoning, costo, requests, por día+modelo+endpoint; filtrable por `api_key_hash` |
| `GET /api/v1/credits` | management key | créditos totales comprados/usados de la cuenta |

**Decisiones confirmadas por el spike:**
1. **Una key de OpenRouter por agente/tenant** — el límite de crédito por key (`limit`/`limit_reset=monthly`) es un freno de costo duro en la fuente, independiente del Core. Revocación quirúrgica por cliente.
2. **La fuente de verdad es `/api/v1/activity` con management key** — única vía con tokens reales (no solo USD) y filtrable por key. El reporting por LLM queda descartado (inaceptable para billing).

**Diseño A2 implementado en MVP (1-dic-2026, commit `ae3ba19`):**
- Worker hosted service del Core que cada `OPENROUTER_USAGE_POLL_INTERVAL_MINUTES` (default 30) consulta `/api/v1/activity` con `OPENROUTER_MANAGEMENT_KEY`; `OPENROUTER_USAGE_API_KEY_HASH` queda disponible como filtro opcional.
- Ventanas idempotentes en `platform.info_usage_logs`: `external_key` SHA-256 por fecha UTC+modelo+permaslug+endpoint+provider, con índice único y actualización de la fila existente al reimportar.
- MVP piloto: todo el consumo importado se atribuye a tenant-zero (`PlatformIds.PlatformTenantId`) mientras no exista mapeo tenant ↔ hash de key.
- `get_usage` ya distingue consumo real (`IsSynthetic=false`); el enforcement existente de cuota consume los mismos `UsageLogs` para llaves `TenantAgent`.

**Pendiente para multi-tenant real:** persistir el mapeo tenant ↔ hash de key OpenRouter y crear una key dedicada por agente con límite mensual. Mientras todos compartan la misma key de inferencia, no hay forma confiable de separar costo por tenant.

**Acción manual requerida del dueño:** crear la management key en el dashboard de OpenRouter (Settings → Keys → create management key) y guardarla como env del Core (`OPENROUTER_MANAGEMENT_KEY`) — nunca en el contenedor de los agentes. La `OPENROUTER_API_KEY` normal de inferencia no habilita `/activity` (responde 403).
