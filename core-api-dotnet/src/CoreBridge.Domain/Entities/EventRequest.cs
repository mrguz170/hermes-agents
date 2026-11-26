using CoreBridge.Domain.Enums;

namespace CoreBridge.Domain.Entities;

public sealed class EventRequest : AuditableEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public required string Folio { get; set; }
    public required string EventTypeName { get; set; }
    public DateOnly EventDate { get; set; }
    public required string ZoneCode { get; set; }
    public required string City { get; set; }
    public required string RequesterName { get; set; }
    public required string RequesterContact { get; set; }
    public decimal EstimatedTotalMxn { get; set; }
    public EventRequestStatus Status { get; set; }
    public DateTimeOffset ConfirmedAt { get; set; }
    public DateTimeOffset? EventStartAt { get; set; }
    public DateTimeOffset? EventEndAt { get; set; }
    public string? VenueName { get; set; }
    public string? VenueAddress { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public int? AttendanceEstimate { get; set; }
    public string? CalendarEventId { get; set; }
    public string? CalendarEventLink { get; set; }
    public DateTimeOffset? CalendarConfirmedAt { get; set; }
    public string? DecisionNotes { get; set; }
}
