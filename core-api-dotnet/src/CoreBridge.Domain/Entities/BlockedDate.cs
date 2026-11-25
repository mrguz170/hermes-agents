namespace CoreBridge.Domain.Entities;

public sealed class BlockedDate : AuditableEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public DateOnly Date { get; set; }
    public string? Reason { get; set; }
}
