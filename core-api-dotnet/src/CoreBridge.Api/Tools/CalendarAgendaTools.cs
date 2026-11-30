using System.ComponentModel;
using CoreBridge.Application.Calendar;
using ModelContextProtocol.Server;

namespace CoreBridge.Api.Tools;

[McpServerToolType]
public sealed class CalendarAgendaTools(ICalendarAgendaService agendaService)
{
    [McpServerTool(
        Name = "list_calendar_events",
        Title = "Listar eventos del calendario",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Lista los eventos del calendario del tenant en un rango de fechas. Por defecto los próximos 30 días. Las fechas en ISO 8601 con offset (p. ej. 2026-12-01T00:00:00-06:00).")]
    public Task<AgendaEventListResult> ListCalendarEventsAsync(
        [Description("Inicio del rango en ISO 8601; por defecto ahora.")] string? timeMin = null,
        [Description("Fin del rango en ISO 8601; por defecto 30 días después.")] string? timeMax = null,
        [Description("Máximo de eventos a devolver (1-100); por defecto 25.")] int? maxResults = null,
        CancellationToken cancellationToken = default) =>
        agendaService.ListEventsAsync(timeMin, timeMax, maxResults, cancellationToken);

    [McpServerTool(
        Name = "create_calendar_event",
        Title = "Crear evento en el calendario",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Crea un evento en el calendario del tenant. Las fechas en ISO 8601 con offset (p. ej. 2026-12-05T18:00:00-06:00). Confirma siempre con el usuario antes de crear.")]
    public Task<AgendaEventResult> CreateCalendarEventAsync(
        [Description("Título del evento.")] string summary,
        [Description("Inicio en ISO 8601 con offset.")] string startAt,
        [Description("Fin en ISO 8601 con offset.")] string endAt,
        [Description("Ubicación opcional.")] string? location = null,
        [Description("Descripción o notas opcionales.")] string? description = null,
        CancellationToken cancellationToken = default) =>
        agendaService.CreateEventAsync(summary, startAt, endAt, location, description, cancellationToken);

    [McpServerTool(
        Name = "update_calendar_event",
        Title = "Editar evento del calendario",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Edita campos de un evento existente del calendario del tenant. Solo se modifican los campos proporcionados. Confirma siempre con el usuario antes de editar.")]
    public Task<AgendaEventResult> UpdateCalendarEventAsync(
        [Description("Id del evento (se obtiene con list_calendar_events).")] string eventId,
        [Description("Título nuevo; vacío conserva el actual.")] string? summary = null,
        [Description("Inicio nuevo en ISO 8601; vacío conserva el actual.")] string? startAt = null,
        [Description("Fin nuevo en ISO 8601; vacío conserva el actual.")] string? endAt = null,
        [Description("Ubicación nueva; vacío conserva la actual.")] string? location = null,
        [Description("Descripción nueva; vacío conserva la actual.")] string? description = null,
        CancellationToken cancellationToken = default) =>
        agendaService.UpdateEventAsync(eventId, summary, startAt, endAt, location, description, cancellationToken);

    [McpServerTool(
        Name = "delete_calendar_event",
        Title = "Eliminar evento del calendario",
        ReadOnly = false,
        Destructive = true,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Elimina un evento del calendario del tenant. DESTRUCTIVO: confirma siempre con el usuario antes de eliminar, mostrando título y fecha del evento.")]
    public Task<AgendaEventResult> DeleteCalendarEventAsync(
        [Description("Id del evento (se obtiene con list_calendar_events).")] string eventId,
        CancellationToken cancellationToken = default) =>
        agendaService.DeleteEventAsync(eventId, cancellationToken);
}
