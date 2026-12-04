using CoreBridge.Domain.Enums;

namespace CoreBridge.Domain.Entities;

public sealed class Tenant : AuditableEntity
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public string? Code { get; set; }
    public TenantStatus Status { get; set; }
    public decimal MonthlyQuotaAmount { get; set; }
    public string MonthlyQuotaCurrency { get; set; } = "USD";
    public string? ContactName { get; set; }
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public string? CalendarId { get; set; }
    public string? TimeZone { get; set; }
}
