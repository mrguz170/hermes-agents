namespace CoreBridge.Infrastructure.Intake;

public sealed record IntakeRowIssue(string File, int Row, string Column, string Message);

public sealed class IntakeImportReport
{
    public int EventTypesUpserted { get; set; }
    public int EventTypesDeactivated { get; set; }
    public int ZonesUpserted { get; set; }
    public int ZonesDeactivated { get; set; }
    public int MusiciansUpserted { get; set; }
    public int MusiciansDeactivated { get; set; }
    public int FaqEntriesWritten { get; set; }
    public int FaqMissingAnswers { get; set; }
    public List<IntakeRowIssue> Errors { get; } = [];
    public List<IntakeRowIssue> Warnings { get; } = [];
    public string? FaqOutputPath { get; set; }

    public bool Success => Errors.Count == 0;

    public IEnumerable<string> ToLines()
    {
        yield return $"Catálogo de servicios: {EventTypesUpserted} insertados/actualizados, {EventTypesDeactivated} desactivados.";
        yield return $"Zonas y recargos: {ZonesUpserted} insertados/actualizados, {ZonesDeactivated} desactivados.";
        yield return $"Músicos/comitiva: {MusiciansUpserted} insertados/actualizados, {MusiciansDeactivated} desactivados.";
        yield return $"FAQ: {FaqEntriesWritten} entradas en el archivo de conocimiento, {FaqMissingAnswers} sin respuesta oficial.";
        if (FaqOutputPath is not null)
            yield return $"Archivo de conocimiento del agente: {FaqOutputPath}";
        foreach (var e in Errors)
            yield return $"ERROR {e.File} fila {e.Row}, columna '{e.Column}': {e.Message}";
        foreach (var w in Warnings)
            yield return $"AVISO {w.File} fila {w.Row}, columna '{w.Column}': {w.Message}";
        yield return Success ? "Importación completada sin errores." : "Importación completada CON ERRORES: las filas con error no se importaron.";
    }
}
