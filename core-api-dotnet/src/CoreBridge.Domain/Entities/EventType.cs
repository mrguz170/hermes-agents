namespace CoreBridge.Domain.Entities;

public sealed class EventType : AuditableEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public required string IncludesText { get; set; }
    public decimal BasePriceMxn { get; set; }
    public int DurationMinutes { get; set; }
}
