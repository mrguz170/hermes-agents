using CoreBridge.Domain.Enums;

namespace CoreBridge.Domain.Entities;

public sealed class BookingDraft : AuditableEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public required string Folio { get; set; }
    public required string ConfirmationCode { get; set; }
    public required string EventTypeCode { get; set; }
    public required string EventTypeName { get; set; }
    public DateOnly EventDate { get; set; }
    public required string ZoneCode { get; set; }
    public required string ZoneName { get; set; }
    public required string City { get; set; }
    public required string RequesterName { get; set; }
    public required string RequesterContact { get; set; }
    public decimal BasePriceMxn { get; set; }
    public decimal SurchargePercent { get; set; }
    public decimal SurchargeAmountMxn { get; set; }
    public decimal EstimatedTotalMxn { get; set; }
    public BookingDraftStatus Status { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? EventStartAt { get; set; }
    public DateTimeOffset? EventEndAt { get; set; }
    public string? VenueName { get; set; }
    public string? VenueAddress { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public int? AttendanceEstimate { get; set; }
    public decimal? ApprovedTotalMxn { get; set; }
    public string? ApprovalNotes { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewedBy { get; set; }
}
