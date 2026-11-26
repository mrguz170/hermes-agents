using System.Globalization;
using System.Text;
using CoreBridge.Domain.Entities;
using CoreBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Infrastructure.Intake;

/// <summary>
/// Importa el paquete de intake (CSVs exportados del Google Sheet maestro) a la BD de un tenant.
/// Upsert por código/nombre; filas ausentes en el CSV se desactivan (no se borran); filas con error se omiten y reportan.
/// </summary>
public sealed class IntakeImportService(CoreBridgeDbContext db, TimeProvider timeProvider)
{
    private const string CatalogFile = "01_catalogo_servicios.csv";
    private const string ZonesFile = "02_zonas_recargos.csv";
    private const string MusiciansFile = "03_musicos.csv";
    private const string FaqFile = "04_politicas_faq.csv";
    private const string Actor = "intake-migrator";

    public async Task<IntakeImportReport> ImportAsync(Guid tenantId, string inputDir, CancellationToken cancellationToken = default)
    {
        var report = new IntakeImportReport();
        var tenantExists = await db.Tenants.AnyAsync(x => x.Id == tenantId, cancellationToken);
        if (!tenantExists)
            throw new ArgumentException($"No existe un tenant con id '{tenantId}'.");

        await ImportCatalogAsync(tenantId, inputDir, report, cancellationToken);
        await ImportZonesAsync(tenantId, inputDir, report, cancellationToken);
        await ImportMusiciansAsync(tenantId, inputDir, report, cancellationToken);
        WriteFaqKnowledge(inputDir, report);

        var now = timeProvider.GetUtcNow();
        foreach (var entity in db.ChangeTracker.Entries<AuditableEntity>())
        {
            if (entity.State == EntityState.Added)
            {
                entity.Entity.CreatedAt = now;
                entity.Entity.CreatedBy = Actor;
            }
            if (entity.State is EntityState.Added or EntityState.Modified)
            {
                entity.Entity.UpdatedAt = now;
                entity.Entity.UpdatedBy = Actor;
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        return report;
    }

    private async Task ImportCatalogAsync(Guid tenantId, string inputDir, IntakeImportReport report, CancellationToken cancellationToken)
    {
        var rows = ReadRows(inputDir, CatalogFile, report);
        if (rows is null) return;

        var existing = await db.EventTypes.IgnoreQueryFilters().Where(x => x.TenantId == tenantId).ToListAsync(cancellationToken);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var line = RowNumber(row);
            var code = row.GetValueOrDefault("codigo") ?? string.Empty;
            var name = row.GetValueOrDefault("nombre") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(code)) { report.Errors.Add(new(CatalogFile, line, "codigo", "El código es obligatorio.")); continue; }
            if (!seen.Add(code)) { report.Errors.Add(new(CatalogFile, line, "codigo", $"Código duplicado en el archivo: '{code}'.")); continue; }
            if (string.IsNullOrWhiteSpace(name)) { report.Errors.Add(new(CatalogFile, line, "nombre", "El nombre es obligatorio.")); continue; }
            if (!TryParseDecimal(row.GetValueOrDefault("tarifa_base_mxn"), out var price) || price < 0)
            { report.Errors.Add(new(CatalogFile, line, "tarifa_base_mxn", $"'{row.GetValueOrDefault("tarifa_base_mxn")}' no es un precio válido.")); continue; }
            if (!int.TryParse(row.GetValueOrDefault("duracion_minutos"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var duration) || duration <= 0)
            { report.Errors.Add(new(CatalogFile, line, "duracion_minutos", $"'{row.GetValueOrDefault("duracion_minutos")}' no es una duración válida (minutos enteros positivos).")); continue; }
            if (!TryParseActivo(row.GetValueOrDefault("activo"), out var activo))
            { report.Errors.Add(new(CatalogFile, line, "activo", "Usa 'si' o 'no'.")); continue; }

            var entity = existing.SingleOrDefault(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));
            if (entity is null)
            {
                entity = new EventType
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Code = code.Trim().ToLowerInvariant(),
                    Name = name,
                    Description = row.GetValueOrDefault("descripcion") ?? string.Empty,
                    IncludesText = row.GetValueOrDefault("que_incluye") ?? string.Empty
                };
                db.EventTypes.Add(entity);
            }
            entity.Name = name.Trim();
            entity.Description = (row.GetValueOrDefault("descripcion") ?? string.Empty).Trim();
            entity.IncludesText = (row.GetValueOrDefault("que_incluye") ?? string.Empty).Trim();
            entity.BasePriceMxn = price;
            entity.DurationMinutes = duration;
            entity.IsActive = activo;
            report.EventTypesUpserted++;
        }

        foreach (var missing in existing.Where(x => x.IsActive && !seen.Contains(x.Code)))
        {
            missing.IsActive = false;
            report.EventTypesDeactivated++;
            report.Warnings.Add(new(CatalogFile, 0, "codigo", $"'{missing.Code}' existe en la BD pero no está en el archivo: se desactivó."));
        }
    }

    private async Task ImportZonesAsync(Guid tenantId, string inputDir, IntakeImportReport report, CancellationToken cancellationToken)
    {
        var rows = ReadRows(inputDir, ZonesFile, report);
        if (rows is null) return;

        var existing = await db.ZoneSurcharges.IgnoreQueryFilters().Where(x => x.TenantId == tenantId).ToListAsync(cancellationToken);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var line = RowNumber(row);
            var code = row.GetValueOrDefault("codigo") ?? string.Empty;
            var name = row.GetValueOrDefault("nombre") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(code)) { report.Errors.Add(new(ZonesFile, line, "codigo", "El código es obligatorio.")); continue; }
            if (!seen.Add(code)) { report.Errors.Add(new(ZonesFile, line, "codigo", $"Código duplicado en el archivo: '{code}'.")); continue; }
            if (string.IsNullOrWhiteSpace(name)) { report.Errors.Add(new(ZonesFile, line, "nombre", "El nombre es obligatorio.")); continue; }
            if (!TryParseDecimal(row.GetValueOrDefault("recargo_porcentaje"), out var percent) || percent < 0 || percent > 100)
            { report.Errors.Add(new(ZonesFile, line, "recargo_porcentaje", $"'{row.GetValueOrDefault("recargo_porcentaje")}' no es un porcentaje válido (0 a 100).")); continue; }
            if (!TryParseActivo(row.GetValueOrDefault("activo"), out var activo))
            { report.Errors.Add(new(ZonesFile, line, "activo", "Usa 'si' o 'no'.")); continue; }

            var entity = existing.SingleOrDefault(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));
            if (entity is null)
            {
                entity = new ZoneSurcharge { Id = Guid.NewGuid(), TenantId = tenantId, Code = code.Trim().ToLowerInvariant(), Name = name };
                db.ZoneSurcharges.Add(entity);
            }
            entity.Name = name.Trim();
            entity.Percent = percent;
            entity.IsActive = activo;
            report.ZonesUpserted++;
        }

        foreach (var missing in existing.Where(x => x.IsActive && !seen.Contains(x.Code)))
        {
            missing.IsActive = false;
            report.ZonesDeactivated++;
            report.Warnings.Add(new(ZonesFile, 0, "codigo", $"'{missing.Code}' existe en la BD pero no está en el archivo: se desactivó."));
        }
    }

    private async Task ImportMusiciansAsync(Guid tenantId, string inputDir, IntakeImportReport report, CancellationToken cancellationToken)
    {
        var rows = ReadRows(inputDir, MusiciansFile, report);
        if (rows is null) return;

        var existing = await db.Musicians.IgnoreQueryFilters().Where(x => x.TenantId == tenantId).ToListAsync(cancellationToken);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var line = RowNumber(row);
            var name = row.GetValueOrDefault("nombre") ?? string.Empty;
            var role = row.GetValueOrDefault("rol_o_instrumento") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name)) { report.Errors.Add(new(MusiciansFile, line, "nombre", "El nombre es obligatorio.")); continue; }
            if (!seen.Add(name)) { report.Errors.Add(new(MusiciansFile, line, "nombre", $"Nombre duplicado en el archivo: '{name}'.")); continue; }
            if (string.IsNullOrWhiteSpace(role)) { report.Errors.Add(new(MusiciansFile, line, "rol_o_instrumento", "El rol o instrumento es obligatorio.")); continue; }
            if (!TryParseActivo(row.GetValueOrDefault("es_contacto_autorizado"), out var autorizado))
            { report.Errors.Add(new(MusiciansFile, line, "es_contacto_autorizado", "Usa 'si' o 'no'.")); continue; }
            if (!TryParseActivo(row.GetValueOrDefault("activo"), out var activo))
            { report.Errors.Add(new(MusiciansFile, line, "activo", "Usa 'si' o 'no'.")); continue; }
            int.TryParse(row.GetValueOrDefault("orden_visualizacion"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var orden);

            var entity = existing.SingleOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
            if (entity is null)
            {
                entity = new Musician { Id = Guid.NewGuid(), TenantId = tenantId, Name = name, Role = role };
                db.Musicians.Add(entity);
            }
            entity.Name = name.Trim();
            entity.Role = role.Trim();
            entity.Phone = string.IsNullOrWhiteSpace(row.GetValueOrDefault("telefono")) ? null : row["telefono"].Trim();
            entity.IsAuthorizedContact = autorizado;
            entity.DisplayOrder = orden;
            entity.IsActive = activo;
            report.MusiciansUpserted++;
        }

        foreach (var missing in existing.Where(x => x.IsActive && !seen.Contains(x.Name)))
        {
            missing.IsActive = false;
            report.MusiciansDeactivated++;
            report.Warnings.Add(new(MusiciansFile, 0, "nombre", $"'{missing.Name}' existe en la BD pero no está en el archivo: se desactivó."));
        }
    }

    private void WriteFaqKnowledge(string inputDir, IntakeImportReport report)
    {
        var rows = ReadRows(inputDir, FaqFile, report);
        if (rows is null) return;

        var grouped = new SortedDictionary<string, List<(string Question, string Answer)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var line = RowNumber(row);
            var category = (row.GetValueOrDefault("categoria") ?? string.Empty).Trim();
            var question = (row.GetValueOrDefault("pregunta") ?? string.Empty).Trim();
            var answer = (row.GetValueOrDefault("respuesta_oficial") ?? string.Empty).Trim();
            if (!TryParseActivo(row.GetValueOrDefault("activo"), out var activo))
            { report.Errors.Add(new(FaqFile, line, "activo", "Usa 'si' o 'no'.")); continue; }
            if (!activo) continue;
            if (string.IsNullOrWhiteSpace(question)) { report.Errors.Add(new(FaqFile, line, "pregunta", "La pregunta es obligatoria.")); continue; }
            if (string.IsNullOrWhiteSpace(answer))
            {
                report.FaqMissingAnswers++;
                report.Warnings.Add(new(FaqFile, line, "respuesta_oficial", $"Sin respuesta oficial — no se incluye en el conocimiento del agente: «{question}»"));
                continue;
            }
            var key = string.IsNullOrWhiteSpace(category) ? "general" : category;
            if (!grouped.TryGetValue(key, out var list)) grouped[key] = list = [];
            list.Add((question, answer));
            report.FaqEntriesWritten++;
        }

        var sb = new StringBuilder();
        sb.AppendLine("# Preguntas frecuentes — respuestas oficiales del negocio");
        sb.AppendLine();
        sb.AppendLine("Usa estas respuestas de forma fiel. Si la pregunta del cliente no está cubierta aquí ni en el catálogo, indica que un integrante del negocio le responderá; no improvises precios ni políticas.");
        foreach (var (category, entries) in grouped)
        {
            sb.AppendLine();
            sb.AppendLine($"## {category}");
            foreach (var (question, answer) in entries)
            {
                sb.AppendLine();
                sb.AppendLine($"**{question}**");
                sb.AppendLine(answer);
            }
        }

        var outputDir = Path.Combine(inputDir, "salida");
        Directory.CreateDirectory(outputDir);
        var path = Path.Combine(outputDir, "agente_faq.md");
        File.WriteAllText(path, sb.ToString());
        report.FaqOutputPath = path;
    }

    private List<Dictionary<string, string>>? ReadRows(string inputDir, string fileName, IntakeImportReport report)
    {
        var path = Path.Combine(inputDir, fileName);
        if (!File.Exists(path))
        {
            report.Errors.Add(new(fileName, 0, "-", $"No se encontró el archivo '{fileName}' en {inputDir}."));
            return null;
        }
        try
        {
            return IntakeCsvReader.Read(path);
        }
        catch (Exception ex)
        {
            report.Errors.Add(new(fileName, 0, "-", $"No se pudo leer el archivo: {ex.Message}"));
            return null;
        }
    }

    private static int RowNumber(Dictionary<string, string> row) =>
        int.TryParse(row.GetValueOrDefault("__row"), out var n) ? n : 0;

    private static bool TryParseDecimal(string? value, out decimal result)
    {
        var text = (value ?? string.Empty).Trim().Replace("$", string.Empty).Replace(" ", string.Empty);
        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out result))
            return true;
        return decimal.TryParse(text.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out result);
    }

    private static bool TryParseActivo(string? value, out bool activo)
    {
        activo = true;
        var text = (value ?? string.Empty).Trim().ToLowerInvariant();
        if (text is "" or "si" or "sí" or "yes" or "1" or "true") return true;
        if (text is "no" or "0" or "false") { activo = false; return true; }
        return false;
    }
}
