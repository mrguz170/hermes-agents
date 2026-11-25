namespace CoreBridge.Domain.Entities;

public sealed class ZoneSurcharge : AuditableEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public required string Code { get; set; }
    public required string Name { get; set; }
    public decimal Percent { get; set; }
}
