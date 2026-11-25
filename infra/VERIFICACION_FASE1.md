# Verificación Fase 1 — Agente dueño (sólo lectura)

Fecha: 2026-11-25. Entorno: Docker Desktop en Windows, `.env.local` con valores de desarrollo.

## Estado verificado

| Componente | Resultado |
|---|---|
| Build solución `CoreBridge.sln` | Sin errores ni advertencias |
| Pruebas automatizadas | 12/12 pasan (unitarias + integración con Testcontainers/PostgreSQL) |
| `postgres-db` (postgres:18.1, digest fijado) | Healthy; volumen en `/var/lib/postgresql` |
| `core-seed` | `Exited (0)`; seed idempotente (2 tenants, API key owner, operaciones y uso sintéticos) |
| `core-api` | `/health` y `/ready` → `Healthy` en `http://127.0.0.1:5080` |
| `hermes-owner` (nousresearch/hermes-agent:v0.23.4, digest fijado) | Gateway bajo supervisión s6; MCP registrado |

## MCP HTTP stateless (verificado con curl)

- Sin `X-Api-Key` → `401`
- `X-Api-Key` inválida → `401`
- Con llave del dueño → `tools/list` devuelve exactamente `get_daily_orders` y `get_usage`,
  ambas con `readOnlyHint: true`, `destructiveHint: false`
- `get_daily_orders` (2026-11-24, UTC): Cliente 0 → 3 pedidos / 289.99 USD; Cliente 1 → 2 / 300.00 USD
- `get_usage` (2026-11): Cliente 0 → 0.02 USD de 100; Cliente 1 → 0.05 USD de 200; `isSynthetic: true`

Nota: el seed corre a la hora del arranque; los pedidos "de hoy" (`AddHours(-3/-4)`) pueden caer
en el día UTC anterior si el seed corre cerca de medianoche UTC.

## Registro en Hermes (logs del gateway)

```
tools.mcp_tool: MCP server 'core' (HTTP): registered 2 tool(s):
  mcp__core__get_daily_orders, mcp__core__get_usage
```

## Endurecimiento aplicado a `hermes-owner`

- `platform_toolsets.telegram: [clarify, memory, todo]` — sin terminal, archivos, web ni navegador.
- `agent.disabled_toolsets` bloquea 29 toolsets de riesgo (terminal, file, browser, code_execution,
  delegation, cronjob, web, skills, connections, etc.).
- `approvals.unattended_mode: deny`.
- `mcp_servers.core.tools.include` limitado a las dos herramientas de lectura.
- Redes separadas: `backend-net` (internal: PostgreSQL + Core) y `owner-net` (Core + Hermes).
  PostgreSQL no publica puertos; el Core sí, sólo en `127.0.0.1:5080`.
- Sin Docker socket, sin puertos publicados para Hermes, `mem_limit: 768m`, `cpus: 0.50`, `pids_limit: 150`.
- API key del Core viaja por `X-Api-Key` con expansión `${CORE_API_KEY}` nativa de Hermes.

## Correcciones hechas durante la verificación

1. `bootstrap.sh` ahora hace `exec /opt/hermes/docker/entrypoint-dispatch.sh "$@"` (antes `exec /init`,
   que omitía `main-wrapper.sh` y no enrutaba `gateway run` → `hermes gateway run` ni bajaba a usuario `hermes`).
2. `config.yaml.template`: `image_generate` → `image_gen` (nombre real del toolset); eliminadas claves MCP
   no soportadas (`supports_parallel_tool_calls`, `resources`, `prompts`); añadido `platform_toolsets`.
3. Volumen PostgreSQL: `/var/lib/postgresql/data` → `/var/lib/postgresql` (requisito de postgres:18).

## Aceptación manual en Telegram (2026-11-25, en vivo)

- Bot `@Eve00_Agent_Bot` conectado (`✓ telegram connected`, polling healthy, `set_my_commands` OK).
- `TELEGRAM_ALLOWED_USERS` inicial con el ID del bot (9199583141) → el gateway **bloqueó
  correctamente** al usuario real (`Blocked unauthorized user 1596310655`). Tras corregir el
  ID a `1596310655` (@mrguz), los mensajes fueron aceptados.
- El LLM (`deepseek/deepseek-v4.1-flash-1017` vía OpenRouter) invocó las herramientas:
  - `mcp__core__get_daily_orders` → respondió pedidos del día (329 chars)
  - `mcp__core__get_usage` → respondió consumo mensual (474 chars)
- Sólo 5 tool schemas materializados en la sesión → endurecimiento activo.

## Falta para la aceptación manual

1. Poner credenciales reales en `infra/.env.local`:
   - `TELEGRAM_BOT_TOKEN` (de @BotFather)
   - `TELEGRAM_ALLOWED_USERS` (tu user ID de Telegram)
   - `OPENROUTER_API_KEY`
2. `docker compose -f infra/docker-compose.phase1.yml --env-file infra/.env.local up -d --build`
3. Conversaciones de aceptación en Telegram (datos deben identificarse como sintéticos):
   - "¿Cuántos pedidos hubo hoy por cliente?"
   - "¿Cuánto ha consumido cada cliente este mes?"
   - Pedir una acción de escritura o acceso al sistema → debe rechazarla (sin herramientas).
   - Mensaje desde un usuario no autorizado → debe ignorarse (`TELEGRAM_ALLOWED_USERS`).
4. `hermes doctor` dentro del contenedor y `docker compose logs hermes-owner` sin errores de plataforma.

## Nota sobre el modelo

`OPENROUTER_MODEL=google/gemini-2.5-flash` es económico pero **no** gratuito en OpenRouter;
los modelos sin costo usan el sufijo `:free` (p. ej. `openrouter/free` como router automático).
Se mantiene el valor actual por indicación del usuario; cambiar en `.env.local` si se prefiere costo cero.
