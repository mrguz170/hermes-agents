using System.ComponentModel;
using CoreBridge.Application.Booking;
using ModelContextProtocol.Server;

namespace CoreBridge.Api.Tools;

[McpServerToolType]
public sealed class ClientBookingTools(IBookingService bookingService, IBookingApprovalService approvalService)
{
    [McpServerTool(
        Name = "get_services",
        Title = "Catálogo de servicios del tenant",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Devuelve el catálogo de tipos de presentación del cliente: nombre, descripción, qué incluye, tarifa base y duración.")]
    public Task<ServiceCatalogResult> GetServicesAsync(CancellationToken cancellationToken = default) =>
        bookingService.GetServicesAsync(cancellationToken);

    [McpServerTool(
        Name = "get_musicians",
        Title = "Integrantes y comitiva autorizada",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Devuelve los integrantes de la agrupación y la comitiva autorizada con sus roles y contactos. Los teléfonos son datos internos: sólo se comparten los de la comitiva autorizada.")]
    public Task<MusicianListResult> GetMusiciansAsync(CancellationToken cancellationToken = default) =>
        bookingService.GetMusiciansAsync(cancellationToken);

    [McpServerTool(
        Name = "check_availability",
        Title = "Disponibilidad de fecha",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Indica si una fecha está libre u ocupada en la agenda del cliente.")]
    public Task<AvailabilityResult> CheckAvailabilityAsync(
        [Description("Fecha del evento en formato yyyy-MM-dd.")] string date,
        CancellationToken cancellationToken = default) =>
        bookingService.CheckAvailabilityAsync(date, cancellationToken);

    [McpServerTool(
        Name = "prepare_booking",
        Title = "Preparar cotización de presentación",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Genera una cotización con folio, código de confirmación y vigencia. No aparta nada; el apartado se crea sólo con confirm_booking.")]
    public Task<PreparedBooking> PrepareBookingAsync(
        [Description("Código del tipo de evento devuelto por get_services (p. ej. evento_privado).")] string eventType,
        [Description("Fecha del evento en formato yyyy-MM-dd.")] string eventDate,
        [Description("Código de zona: puebla_local, puebla_estado o foraneo_nacional.")] string zone,
        [Description("Ciudad donde será el evento.")] string city,
        [Description("Nombre completo del solicitante.")] string requesterName,
        [Description("Teléfono o correo del solicitante.")] string requesterContact,
        CancellationToken cancellationToken = default) =>
        bookingService.PrepareBookingAsync(
            new PrepareBookingRequest(eventType, eventDate, zone, city, requesterName, requesterContact),
            cancellationToken);

    [McpServerTool(
        Name = "submit_booking_request",
        Title = "Enviar solicitud de cotización para revisión",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Registra una solicitud de cotización con fecha, horario, ubicación y datos del solicitante. NO devuelve precio ni código: la comitiva debe aprobarla primero. Devuelve folio para seguimiento.")]
    public Task<SubmittedBookingRequest> SubmitBookingRequestAsync(
        [Description("Código del tipo de evento devuelto por get_services (p. ej. evento_privado).")] string eventType,
        [Description("Fecha del evento en formato yyyy-MM-dd.")] string eventDate,
        [Description("Hora de inicio en formato HH:mm (24 h, hora local del negocio).")] string startTime,
        [Description("Hora de fin en formato HH:mm (24 h, hora local del negocio).")] string endTime,
        [Description("Código de zona: puebla_local, puebla_estado o foraneo_nacional.")] string zone,
        [Description("Ciudad donde será el evento.")] string city,
        [Description("Nombre del salón, jardín o ubicación del evento.")] string venueName,
        [Description("Dirección del evento.")] string venueAddress,
        [Description("Nombre completo del solicitante.")] string requesterName,
        [Description("Teléfono o correo del solicitante.")] string requesterContact,
        [Description("Latitud del pin de ubicación si el cliente la compartió (opcional, -90 a 90).")] decimal? latitude = null,
        [Description("Longitud del pin de ubicación si el cliente la compartió (opcional, -180 a 180).")] decimal? longitude = null,
        [Description("Número aproximado de asistentes al evento (opcional; pregunta naturalmente al cliente).")] int? attendanceEstimate = null,
        CancellationToken cancellationToken = default) =>
        approvalService.SubmitBookingRequestAsync(
            new SubmitBookingRequestInput(eventType, eventDate, startTime, endTime, zone, city, venueName, venueAddress, requesterName, requesterContact, latitude, longitude, attendanceEstimate),
            cancellationToken);

    [McpServerTool(
        Name = "accept_approved_quote",
        Title = "Aceptar cotización aprobada",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Registra la aceptación del cliente de una cotización ya aprobada por la comitiva, usando folio + código. Idempotente. El apartado final requiere confirmación de la comitiva en Calendar.")]
    public Task<AcceptedQuoteResult> AcceptApprovedQuoteAsync(
        [Description("Folio de la cotización aprobada.")] string folio,
        [Description("Código de confirmación de 4 dígitos compartido con la cotización aprobada.")] string confirmationCode,
        CancellationToken cancellationToken = default) =>
        approvalService.AcceptApprovedQuoteAsync(folio, confirmationCode, cancellationToken);

    [McpServerTool(
        Name = "get_booking_status",
        Title = "Consultar estado de una solicitud por folio",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Consulta el estado de una solicitud/apartado por folio. Sólo muestra el monto cuando la cotización ya fue aprobada por la comitiva.")]
    public Task<BookingStatusResult> GetBookingStatusAsync(
        [Description("Folio de la solicitud (p. ej. BK-20261220-A1B2C3).")] string folio,
        CancellationToken cancellationToken = default) =>
        approvalService.GetBookingStatusAsync(folio, cancellationToken);

    [McpServerTool(
        Name = "confirm_booking",
        Title = "Confirmar apartado de presentación",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Confirma el apartado de una cotización usando folio + código. Es idempotente: repetir con el mismo folio devuelve el mismo apartado.")]
    public Task<ConfirmedBooking> ConfirmBookingAsync(
        [Description("Folio devuelto por prepare_booking (p. ej. BK-20261220-A1B2).")] string folio,
        [Description("Código de confirmación de 4 dígitos devuelto por prepare_booking.")] string confirmationCode,
        CancellationToken cancellationToken = default) =>
        bookingService.ConfirmBookingAsync(folio, confirmationCode, cancellationToken);
}
