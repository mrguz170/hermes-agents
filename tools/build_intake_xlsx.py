"""Genera el workbook bootstrap del intake maestro a partir de los CSV del repo.

Uso:
    python tools/build_intake_xlsx.py [salida.xlsx]

Requiere openpyxl. El .xlsx resultante sólo sirve para crear el Google Sheet
maestro una vez; después la fuente operativa es el Google Sheet nativo.
"""
import csv
import sys
from pathlib import Path

try:
    from openpyxl import Workbook
    from openpyxl.styles import Font, PatternFill
    from openpyxl.utils import get_column_letter
except ImportError:
    sys.exit("pip install openpyxl")

ROOT = Path(__file__).resolve().parent.parent / "docs" / "intake"
OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT.parent / "cliente" / "RK-Intake-maestro-BOOTSTRAP.xlsx"

TABS = [
    ("01_catalogo_servicios", "01_catalogo_servicios.csv"),
    ("02_zonas_recargos", "02_zonas_recargos.csv"),
    ("03_musicos", "03_musicos.csv"),
    ("04_politicas_faq", "04_politicas_faq.csv"),
]

HEADER_FILL = PatternFill("solid", fgColor="1F4E79")
HEADER_FONT = Font(color="FFFFFF", bold=True)
CODE_FILL = PatternFill("solid", fgColor="D9D9D9")

wb = Workbook()
ws0 = wb.active
ws0.title = "00_INICIO"
ws0.append(["campo", "valor"])
inicio = [
    ("estado_paquete", "borrador"),
    ("responsable_banda", ""),
    ("fecha_ultima_revision", ""),
    ("notas", "Leer 00_LEEME del paquete antes de editar. No crear copias de este archivo."),
]
for row in inicio:
    ws0.append(list(row))
ws0.append([])
ws0.append(["Estados válidos", "borrador -> en_revision -> aprobado"])
ws0.append(["Regla de oro", "Toda corrección se hace en ESTE Google Sheet; no se duplican archivos."])
ws0.append(["Agenda", "No se captura aquí: la disponibilidad sale del Google Calendar del grupo."])
ws0.column_dimensions["A"].width = 26
ws0.column_dimensions["B"].width = 90
for cell in ws0[1]:
    cell.fill = HEADER_FILL
    cell.font = HEADER_FONT

for tab_name, csv_name in TABS:
    ws = wb.create_sheet(tab_name)
    with open(ROOT / csv_name, newline="", encoding="utf-8") as f:
        rows = list(csv.reader(f))
    for r, row in enumerate(rows, start=1):
        ws.append(row)
        if r == 1:
            for cell in ws[1]:
                cell.fill = HEADER_FILL
                cell.font = HEADER_FONT
    if rows:
        for idx, header in enumerate(rows[0], start=1):
            width = max((len(str(row[idx - 1])) for row in rows if len(row) >= idx), default=10)
            ws.column_dimensions[get_column_letter(idx)].width = min(max(width + 2, 12), 60)
            if header == "codigo":
                for r in range(2, len(rows) + 2):
                    ws.cell(row=r, column=idx).fill = CODE_FILL
        ws.freeze_panes = "A2"

OUT.parent.mkdir(parents=True, exist_ok=True)
wb.save(OUT)
print(f"bootstrap generado: {OUT}")
print("recuerda: subir a Drive, convertir a Google Sheet nativo y dejar de editar el xlsx")
