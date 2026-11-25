#!/usr/bin/env python3
"""Valida el paquete docs/intake sin dependencias externas."""

from __future__ import annotations

import argparse
import csv
import re
import sys
from datetime import datetime
from decimal import Decimal, InvalidOperation
from pathlib import Path

CODE_RE = re.compile(r"^[a-z0-9]+(?:_[a-z0-9]+)*$")
PHONE_RE = re.compile(r"^\+\d{1,3}(?:[ \d]{6,16})$")

SPECS = {
    "01_catalogo_servicios.csv": [
        "codigo",
        "nombre",
        "descripcion",
        "que_incluye",
        "tarifa_base_mxn",
        "duracion_minutos",
        "activo",
    ],
    "02_zonas_recargos.csv": ["codigo", "nombre", "recargo_porcentaje", "activo"],
    "03_agenda_bloqueada.csv": ["fecha", "motivo", "activo"],
    "04_musicos.csv": [
        "nombre",
        "rol_o_instrumento",
        "telefono",
        "es_contacto_autorizado",
        "orden_visualizacion",
        "activo",
    ],
    "05_politicas_faq.csv": ["categoria", "pregunta", "respuesta_oficial", "activo"],
}

errors: list[str] = []
warnings: list[str] = []


def error(file: str, line: int, message: str) -> None:
    errors.append(f"{file}:{line}: {message}")


def warn(file: str, line: int, message: str) -> None:
    warnings.append(f"{file}:{line}: {message}")


def is_bool(value: str) -> bool:
    return value.strip().lower() in {"si", "no"}


def is_decimal(value: str, minimum: Decimal = Decimal("0")) -> bool:
    if not value or "," in value or "$" in value:
        return False
    try:
        return Decimal(value) >= minimum
    except InvalidOperation:
        return False


def read_csv(path: Path) -> tuple[list[str], list[dict[str, str]]]:
    with path.open("r", encoding="utf-8-sig", newline="") as handle:
        reader = csv.DictReader(handle)
        rows = list(reader)
        return list(reader.fieldnames or []), rows


def validate_headers(file: str, header: list[str]) -> bool:
    expected = SPECS[file]
    if header != expected:
        error(file, 1, f"encabezado inválido; esperado exactamente: {','.join(expected)}")
        return False
    return True


def validate_shape(file: str, rows: list[dict[str, str]]) -> None:
    for index, row in enumerate(rows, start=2):
        if None in row:
            error(file, index, "la fila tiene más columnas que el encabezado")
        if any(value is None for value in row.values()):
            error(file, index, "la fila tiene menos columnas que el encabezado")


def validate_unique(file: str, rows: list[dict[str, str]], columns: list[str]) -> None:
    seen: dict[tuple[str, ...], int] = {}
    for index, row in enumerate(rows, start=2):
        key = tuple((row.get(column) or "").strip().lower() for column in columns)
        if not any(key):
            continue
        if key in seen:
            error(file, index, f"clave duplicada {'/'.join(columns)}: ya aparece en la fila {seen[key]}")
        else:
            seen[key] = index


def validate_services(file: str, rows: list[dict[str, str]]) -> None:
    if not rows:
        error(file, 1, "el catálogo de servicios no puede quedar vacío")
    for index, row in enumerate(rows, start=2):
        code = row["codigo"].strip()
        if not CODE_RE.fullmatch(code):
            error(file, index, f"código de servicio inválido: {code!r}")
        for column in ("nombre", "descripcion", "que_incluye"):
            if not row[column].strip():
                error(file, index, f"{column} es obligatorio")
        if not is_decimal(row["tarifa_base_mxn"]):
            error(file, index, "tarifa_base_mxn debe ser número positivo sin $ ni comas")
        if not row["duracion_minutos"].isdigit() or int(row["duracion_minutos"]) <= 0:
            error(file, index, "duracion_minutos debe ser entero positivo")
        if not is_bool(row["activo"]):
            error(file, index, "activo debe ser si/no")
    validate_unique(file, rows, ["codigo"])


def validate_zones(file: str, rows: list[dict[str, str]]) -> None:
    if not rows:
        error(file, 1, "las zonas no pueden quedar vacías")
    for index, row in enumerate(rows, start=2):
        code = row["codigo"].strip()
        if not CODE_RE.fullmatch(code):
            error(file, index, f"código de zona inválido: {code!r}")
        if not row["nombre"].strip():
            error(file, index, "nombre es obligatorio")
        if not is_decimal(row["recargo_porcentaje"]):
            error(file, index, "recargo_porcentaje debe ser número sin %")
        if not is_bool(row["activo"]):
            error(file, index, "activo debe ser si/no")
    validate_unique(file, rows, ["codigo"])


def validate_blocked_dates(file: str, rows: list[dict[str, str]]) -> None:
    for index, row in enumerate(rows, start=2):
        try:
            if not re.fullmatch(r"\d{4}-\d{2}-\d{2}", row["fecha"]):
                raise ValueError("formato no exacto")
            datetime.strptime(row["fecha"], "%Y-%m-%d")
        except ValueError:
            error(file, index, "fecha debe usar formato aaaa-mm-dd válido")
        if not row["motivo"].strip():
            warn(file, index, "motivo vacío; se recomienda explicar el bloqueo")
        if not is_bool(row["activo"]):
            error(file, index, "activo debe ser si/no")
    validate_unique(file, rows, ["fecha"])


def validate_musicians(file: str, rows: list[dict[str, str]]) -> None:
    if not rows:
        error(file, 1, "la lista de músicos/comitiva no puede quedar vacía")
    authorized = 0
    orders: dict[str, int] = {}
    for index, row in enumerate(rows, start=2):
        for column in ("nombre", "rol_o_instrumento"):
            if not row[column].strip():
                error(file, index, f"{column} es obligatorio")
        if not is_bool(row["es_contacto_autorizado"]):
            error(file, index, "es_contacto_autorizado debe ser si/no")
        if row["es_contacto_autorizado"].strip().lower() == "si":
            authorized += 1
            if not PHONE_RE.fullmatch(row["telefono"].strip()):
                error(file, index, "contacto autorizado requiere teléfono internacional válido")
        elif row["telefono"].strip() and not PHONE_RE.fullmatch(row["telefono"].strip()):
            warn(file, index, "teléfono no parece formato internacional")
        order = row["orden_visualizacion"].strip()
        if order:
            if not order.isdigit() or int(order) <= 0:
                error(file, index, "orden_visualizacion debe ser entero positivo")
            elif order in orders:
                error(file, index, f"orden_visualizacion duplicado con la fila {orders[order]}")
            else:
                orders[order] = index
        if not is_bool(row["activo"]):
            error(file, index, "activo debe ser si/no")
    if authorized == 0:
        error(file, 1, "debe existir al menos un contacto autorizado")
    validate_unique(file, rows, ["nombre"])


def validate_faq(file: str, rows: list[dict[str, str]]) -> None:
    if not rows:
        error(file, 1, "políticas/FAQ no puede quedar vacío")
    for index, row in enumerate(rows, start=2):
        category = row["categoria"].strip()
        if not CODE_RE.fullmatch(category):
            error(file, index, f"categoría inválida: {category!r}")
        if not row["pregunta"].strip():
            error(file, index, "pregunta es obligatoria")
        if row["activo"].strip().lower() == "si" and not row["respuesta_oficial"].strip():
            warn(file, index, "respuesta_oficial pendiente para una política/FAQ activa")
        if not is_bool(row["activo"]):
            error(file, index, "activo debe ser si/no")
    validate_unique(file, rows, ["categoria", "pregunta"])


def validate_manifest(root: Path) -> None:
    manifest = root / "intake.manifest.yaml"
    if not manifest.exists():
        errors.append("intake.manifest.yaml:1: falta el manifiesto")
        return
    text = manifest.read_text(encoding="utf-8")
    if "schema_version: intake-v1" not in text:
        errors.append("intake.manifest.yaml:1: schema_version debe ser intake-v1")
    for file in SPECS:
        if file not in text:
            errors.append(f"intake.manifest.yaml:1: no declara {file}")


def main() -> int:
    parser = argparse.ArgumentParser(description="Valida el paquete docs/intake")
    parser.add_argument("path", nargs="?", default="docs/intake", help="carpeta del paquete intake")
    parser.add_argument("--strict", action="store_true", help="convierte advertencias en error")
    args = parser.parse_args()

    root = Path(args.path)
    if not root.is_dir():
        print(f"ERROR: no existe la carpeta {root}", file=sys.stderr)
        return 2

    validate_manifest(root)
    validators = {
        "01_catalogo_servicios.csv": validate_services,
        "02_zonas_recargos.csv": validate_zones,
        "03_agenda_bloqueada.csv": validate_blocked_dates,
        "04_musicos.csv": validate_musicians,
        "05_politicas_faq.csv": validate_faq,
    }
    total_rows = 0
    for file in SPECS:
        path = root / file
        if not path.exists():
            errors.append(f"{file}:1: falta el archivo")
            continue
        header, rows = read_csv(path)
        total_rows += len(rows)
        if validate_headers(file, header):
            validate_shape(file, rows)
            validators[file](file, rows)

    for message in warnings:
        print(f"ADVERTENCIA: {message}")
    for message in errors:
        print(f"ERROR: {message}")

    failed = bool(errors) or (args.strict and bool(warnings))
    status = "ERROR" if failed else "OK"
    print(f"{status}: {len(SPECS)} archivos, {total_rows} filas, {len(errors)} errores, {len(warnings)} advertencias")
    return 1 if failed else 0


if __name__ == "__main__":
    raise SystemExit(main())
