# Arquitectura de infraestructura — Hermes multi-tenant

**Estado:** decisiones de diseño documentadas (2026-11-27). Documento de referencia para escalar; no describe el presente sino el camino.
**Audiencia:** operación de la plataforma (OwnerAdmin). No es documento cliente-facing.

---

## 1. Contexto del sistema

- **Agentes:** contenedores independientes de Hermes Agent. Piloto: 1 agente dueño + 1 agente cliente; crecimiento esperado: ~5 agentes (1 dueño + 4 clientes). Los agentes son deliberadamente "tontos": sin terminal, sin archivos, sin web — conversan y llaman herramientas del Core, nada más.
- **Orquestación:** API/servidor MCP en .NET Core — punto central de herramientas, reglas de negocio y control de acceso. `tenant_id` se deriva de la API key, nunca del contenido del mensaje. Los agentes no se comunican entre sí, ni dentro ni entre VPS.
- **Persistencia:** PostgreSQL sin exposición pública, consumida solo por el Core.
- **Desacoplamiento:** cada agente se configura con `MCP_SERVER_URL` + API key por variables de entorno — mover un contenedor entre VPS es cambiar una variable, no código.

## 2. Invariantes de arquitectura (no negociables al escalar)

1. El Core es el único punto de verdad de negocio; ninguna lógica de negocio vive en los agentes.
2. Los agentes nunca se comunican directamente entre sí — todo pasa por el Core.
3. PostgreSQL nunca se expone a internet público.
4. El aislamiento entre tenants lo garantiza la API key + `tenant_id`, no la red — la red protege contra atacantes externos, no sustituye la autenticación.
5. Los secretos viven en archivos montados o docker secrets, nunca en el repo ni visibles en variables de entorno triviales.

## 3. Hechos que gobiernan las decisiones

- **La latencia interna es irrelevante:** cada mensaje invoca un LLM remoto (2-15 s por internet público). Los 1-5 ms de red interna entre VPS no existen en comparación. Se optimiza red por seguridad y simplicidad, no por velocidad.
- **El Core es el punto único de fallo del negocio** — la centralización es la arquitectura correcta, así que no se evita: se mitiga (backups, reconstrucción rápida, monitoreo).
- **El webhook de WhatsApp es el único componente que necesita exposición pública** — y ni siquiera directa si se usa Cloudflare Tunnel.
- **Un VPS de 4vCPU/8GB aguanta el piloto y probablemente los 5 agentes esperados** — los contenedores de agente son ligeros en reposo y el trabajo pesado lo hace el LLM remoto. Multi-VPS prematuro es complejidad sin beneficio medido.

## 4. Decisión de red privada para el escenario multi-VPS

| Opción | Pros | Contras | Veredicto |
|---|---|---|---|
| VPC del proveedor (Hetzner private network) | Cero software extra, latencia mínima, gratis, firewall nativo | Ata al proveedor; misma región | **Opción por defecto si ambos VPS son del mismo proveedor** |
| Tailscale | Multi-proveedor/nube, ACLs por máquina, MagicDNS, acceso de administración seguro incluido | Dependencia del servicio de coordinación (tráfico sí es P2P directo) | **Opción multi-proveedor o si se quiere acceso admin cómodo** |
| WireGuard manual | Sin dependencias, performance máximo | Gestión manual de claves/rotación/NAT — costo operativo permanente | No recomendado a esta escala |
| HTTPS público + proxy + auth | Sin red privada, funciona en cualquier par de máquinas | Expone el Core a internet (escaneos, fuerza bruta, 0-days del proxy) | Fallback, inferior a red privada para tráfico interno |

**No se construye VPN por anticipado.** Con las env vars actuales, la migración de 1 a 2 VPS es una operación de horas, no un cambio de arquitectura.

## 5. Decisiones tomadas

1. **Piloto: 1 VPS (objetivo 4vCPU/8GB, ~$8-15 USD/mes)** con la topología docker-compose actual (redes internas aisladas, Postgres en localhost).
2. **Cloudflare Tunnel para el webhook de WhatsApp** — el VPS no expone ningún puerto público; el túnel sale hacia Cloudflare. Elimina la mayor parte de la superficie de ataque.
3. **Backups automáticos de Postgres a object storage externo** (pg_dump programado + rclone) — con restauración ensayada, no solo configurada.
4. **Secrets como archivos montados** (patrón ya aplicado con `gcal.json`) uniformemente.
5. **Observabilidad mínima desde el día 1:** healthchecks + ping externo al endpoint de salud + alertas de cuota por tenant (ver `PLAN_SEGURIDAD_COSTOS.md`).
6. **Despliegue reproducible:** levantar un VPS nuevo desde cero = instalar docker, clonar repo, llenar `.env`, `compose up` — objetivo < 30 minutos.
7. **pgvector NO se incorpora por anticipado** — no hay caso de uso actual; se evalúa cuando exista uno real (p. ej. búsqueda semántica sobre historiales).

## 6. Camino de escalado documentado (no construido)

| Escenario | Disparador medido | Acción |
|---|---|---|
| 1 VPS más grande | RAM/CPU sostenidamente >70% | Escalar vertical (8→16 GB) — es una línea de cambio en el panel del proveedor |
| 2 VPS mismo proveedor | Más agentes de los que caben, o separación de carga | VPC privada del proveedor; agentes se mueven cambiando `MCP_SERVER_URL` a la IP privada del Core; Postgres migra con pg_dump/restore en ventana corta |
| 2 VPS multi-proveedor | Razones de costo/disponibilidad | Tailscale en lugar de VPC |
| Pérdida de datos inaceptable | Volumen comercial real | PostgreSQL gestionado externo (Neon/Supabase/RDS) o replica de backups con restauración probada frecuente |

En todos los escenarios: el Core y Postgres viven en un solo nodo; los agentes se distribuyen; la comunicación agente→Core es la única que cruza máquinas.

## 7. Tabla comparativa resumen

| Criterio | 1 VPS escalado | 2 VPS mismo proveedor (VPC) | 2 VPS multi-proveedor (Tailscale) | Core/DB gestionado separado |
|---|---|---|---|---|
| Costo mensual aprox. | $10-20 USD | $20-40 USD | $20-40 USD (Tailscale gratis <100 máquinas) | $15-45 USD |
| Complejidad operativa | Mínima | Baja-media | Media | Media |
| Punto de fallo único | Todo el sistema (aceptable en piloto) | Solo el nodo Core | Solo el nodo Core | La red (DB sobrevive sola) |
| Seguridad de red | Redes docker internas, webhook vía tunnel | Tráfico interno no sale del proveedor | Cifrado P2P en cualquier red | Depende del proveedor de DB |
| Cuándo conviene | **Piloto (ahora)** | >5-8 agentes o separación de carga medida | Mezcla de proveedores | Pérdida de datos comercialmente inaceptable |

## 8. Riesgos aceptados conscientemente

- En el piloto, un solo VPS es un punto de fallo total — se acepta a cambio de simplicidad, mitigado por backups externos y despliegue reproducible rápido.
- El Core centraliza el fallo de todos los tenants incluso en multi-VPS — es consecuencia del diseño correcto (narrow waist), se mitiga con monitoreo y reconstrucción rápida, no con distribución del Core.
- La cuota de consumo LLM por tenant es el freno de gasto (enforcement documentado en `PLAN_SEGURIDAD_COSTOS.md`); la infraestructura no protege contra abuso de tokens — eso es responsabilidad de la capa de aplicación.
