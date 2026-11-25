using System.ComponentModel;
using CoreBridge.Application.Booking;
using ModelContextProtocol.Server;

namespace CoreBridge.Api.Tools;

[McpServerToolType]
public sealed class TenantAdminTools(IBookingApprovalService approvalService)
{
    [McpServerTool(
        Name = "get_pending_quote_requests",
        Title = "Solicitudes de cotización pendientes de revisión",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Lista las solicitudes de cotización del tenant pendientes de revisión por la comitiva, con todos los datos del evento y montos estimados.")]
    public Task<PendingQuoteListResult> GetPendingQuoteRequestsAsync(CancellationToken cancellationToken = default) =>
        approvalService.GetPendingQuoteRequestsAsync(cancellationToken);

    [McpServerTool(
        Name = "approve_quote_request",
        Title = "Aprobar cotización para compartir al cliente",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Aprueba una solicitud de cotización. Genera folio público, código y vigencia para compartir al cliente. Puede ajustar el monto total. Idempotente: repetir devuelve la misma cotización aprobada.")]
    public Task<ApprovedQuoteResult> ApproveQuoteRequestAsync(
        [Description("Folio de la solicitud (p. ej. BK-20261220-A1B2C3).")] string folio,
        [Description("Monto total ajustado en MXN; vacío usa el estimado calculado.")] decimal? adjustedTotalMxn = null,
        [Description("Notas internas de la decisión.")] string? notes = null,
        CancellationToken cancellationToken = default) =>
        approvalService.ApproveQuoteRequestAsync(folio, adjustedTotalMxn, notes, cancellationToken);

    [McpServerTool(
        Name = "reject_quote_request",
        Title = "Rechazar solicitud de cotización",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Rechaza una solicitud de cotización pendiente. Idempotente.")]
    public Task<RejectedQuoteResult> RejectQuoteRequestAsync(
        [Description("Folio de la solicitud.")] string folio,
        [Description("Motivo del rechazo.")] string? notes = null,
        CancellationToken cancellationToken = default) =>
        approvalService.RejectQuoteRequestAsync(folio, notes, cancellationToken);

    [McpServerTool(
        Name = "get_pending_calendar_confirmations",
        Title = "Apartados pendientes de confirmación en Calendar",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Lista los apartados aceptados por clientes que esperan confirmación final de la comitiva para crear el evento en Google Calendar.")]
    public Task<PendingCalendarListResult> GetPendingCalendarConfirmationsAsync(CancellationToken cancellationToken = default) =>
        approvalService.GetPendingCalendarConfirmationsAsync(cancellationToken);

    [McpServerTool(
        Name = "confirm_calendar_event",
        Title = "Confirmar apartado y crear evento en Google Calendar",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = true,
        UseStructuredContent = true)]
    [Description("Confirma el apartado final y crea el evento en Google Calendar con fecha, hora y ubicación. Idempotente: repetir devuelve el mismo apartado sin duplicar el evento.")]
    public Task<CalendarConfirmedResult> ConfirmCalendarEventAsync(
        [Description("Folio del apartado aceptado.")] string folio,
        CancellationToken cancellationToken = default) =>
        approvalService.ConfirmCalendarEventAsync(folio, cancellationToken);

    [McpServerTool(
        Name = "reject_calendar_event",
        Title = "Rechazar apartado antes de Calendar",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Rechaza un apartado aceptado antes de crear el evento en Calendar. Idempotente.")]
    public Task<CalendarRejectedResult> RejectCalendarEventAsync(
        [Description("Folio del apartado.")] string folio,
        [Description("Motivo del rechazo.")] string? notes = null,
        CancellationToken cancellationToken = default) =>
        approvalService.RejectCalendarEventAsync(folio, notes, cancellationToken);
}
