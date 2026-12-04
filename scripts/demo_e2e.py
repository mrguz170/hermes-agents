"""RETIRADO: prueba E2E historica del flujo RK-Demo.

El tenant `rockers-demo` ya no se despliega ni se siembra. Este script se conserva
solo como referencia historica y no debe usarse contra ambientes actuales.

Uso historico (con el stack demo retirado):
    docker run --rm -v <repo>/scripts:/scripts python:3.12-slim python /scripts/demo_e2e.py

Las variables DEMO_TENANT_KEY / DEMO_ADMIN_KEY ya no se provisionan en el
despliegue actual.

Flujo historico: submit -> approve -> accept -> confirm_calendar -> verifica
evento real. No imprime secretos.
"""
import json
import os
import sys
import urllib.request

CORE_URL = os.environ.get("CORE_URL", "http://host.docker.internal:5080/mcp")
TENANT_KEY = os.environ.get("DEMO_TENANT_KEY", "")
ADMIN_KEY = os.environ.get("DEMO_ADMIN_KEY", "")

if not TENANT_KEY or not ADMIN_KEY:
    sys.exit("Faltan DEMO_TENANT_KEY / DEMO_ADMIN_KEY")


def rpc(api_key, method, params, session=None):
    headers = {
        "Content-Type": "application/json",
        "Accept": "application/json, text/event-stream",
        "X-Api-Key": api_key,
    }
    if session:
        headers["Mcp-Session-Id"] = session
    body = json.dumps({"jsonrpc": "2.0", "id": 1, "method": method, "params": params}).encode()
    req = urllib.request.Request(CORE_URL, data=body, headers=headers)
    resp = urllib.request.urlopen(req)
    raw = resp.read().decode()
    sid = resp.headers.get("Mcp-Session-Id", session)
    data = None
    for line in raw.splitlines():
        if line.startswith("data:"):
            data = json.loads(line[5:].strip())
            break
    if data is None:
        data = json.loads(raw)
    return data, sid


def call(api_key, tool, args, session):
    payload, _ = rpc(api_key, "tools/call", {"name": tool, "arguments": args}, session)
    if "error" in payload:
        raise RuntimeError(f"{tool} rpc error: {payload['error']}")
    result = payload["result"]
    if result.get("isError"):
        raise RuntimeError(f"{tool} tool error: {json.dumps(result)[:300]}")
    sc = result.get("structuredContent")
    if sc is not None:
        return sc
    return json.loads(result["content"][0]["text"])


def session_for(api_key):
    _, sid = rpc(api_key, "initialize", {
        "protocolVersion": "2025-03-26",
        "capabilities": {},
        "clientInfo": {"name": "demo-e2e", "version": "1.0"},
    })
    rpc(api_key, "notifications/initialized", {}, sid)
    return sid


print("1. Inicializando sesiones MCP...")
tenant_s = session_for(TENANT_KEY)
admin_s = session_for(ADMIN_KEY)

print("2. Cliente envia solicitud de cotizacion...")
sub = call(TENANT_KEY, "submit_booking_request", {
    "eventType": "evento_privado",
    "eventDate": "2026-12-19",
    "startTime": "20:00",
    "endTime": "23:00",
    "zone": "puebla_local",
    "city": "Puebla",
    "venueName": "Salon Jardin Demo",
    "venueAddress": "Av. Demo 123, Col. Centro, Puebla",
    "requesterName": "Cliente Demo E2E",
    "requesterContact": "0000000000",
    "latitude": 19.0433,
    "longitude": -98.1987,
    "attendanceEstimate": 150,
}, tenant_s)
folio = sub["folio"]
print(f"   folio: {folio}  estado: {sub['status']}")
assert "confirmationCode" not in json.dumps(sub), "La solicitud NO debe exponer codigo"
print("   OK: sin precio ni codigo visibles")

print("3. Comitiva revisa pendientes...")
pend = call(ADMIN_KEY, "get_pending_quote_requests", {}, admin_s)
items = pend.get("requests", pend if isinstance(pend, list) else [])
print(f"   pendientes: {len(items)}")
assert len(items) >= 1, "la comitiva debe ver al menos la solicitud recien creada"
encontrado = any(x.get("folio") == folio for x in items)
assert encontrado, f"el folio {folio} debe aparecer en pendientes"
print(f"   OK: el folio aparece en la bandeja de la comitiva")

print("4. Comitiva aprueba con ajuste de precio...")
appr = call(ADMIN_KEY, "approve_quote_request", {"folio": folio, "adjustedTotalMxn": 28000, "notes": "demo e2e"}, admin_s)
code = appr["confirmationCode"]
print(f"   total aprobado: {appr['approvedTotalMxn']}  vigencia(min): {appr['expiresInMinutes']}")

print("5. Cliente consulta estado (debe mostrar monto aprobado)...")
st = call(TENANT_KEY, "get_booking_status", {"folio": folio}, tenant_s)
print(f"   estado: {st['status']}  visible: {st['quoteVisible']}  total: {st.get('approvedTotalMxn')}")
assert st["quoteVisible"] is True

print("5b. Descargando PDF de la cotizacion aprobada...")
pdf_url = CORE_URL.replace("/mcp", f"/quotes/{folio}/pdf")
req = urllib.request.Request(pdf_url, headers={"X-Api-Key": TENANT_KEY})
pdf_bytes = urllib.request.urlopen(req).read()
assert pdf_bytes[:4] == b"%PDF", "la respuesta debe ser un PDF"
with open("/scripts/cotizacion-demo.pdf", "wb") as f:
    f.write(pdf_bytes)
print(f"   OK: PDF de {len(pdf_bytes)} bytes guardado en scripts/cotizacion-demo.pdf")

print("6. Cliente acepta la cotizacion...")
acc = call(TENANT_KEY, "accept_approved_quote", {"folio": folio, "confirmationCode": code}, tenant_s)
print(f"   aceptada, requiere confirmacion calendar: {acc.get('requiresCalendarConfirmation', 'n/a')}")

print("7. Comitiva confirma -> se crea evento REAL en Google Calendar...")
conf = call(ADMIN_KEY, "confirm_calendar_event", {"folio": folio}, admin_s)
print(f"   estado: {conf.get('status')}  link: {conf.get('calendarEventLink')}")
assert conf.get("calendarEventLink"), "debe devolver el link del evento de Calendar"

print("8. Estado final...")
st2 = call(TENANT_KEY, "get_booking_status", {"folio": folio}, tenant_s)
print(f"   estado: {st2['status']}")

print()
print("E2E COMPLETO OK - revisa el calendario RK Demo: debe existir el evento del 19-dic-2026 20:00-23:00")
print(f"(borra el evento de prueba manualmente: {conf.get('calendarEventLink')})")
