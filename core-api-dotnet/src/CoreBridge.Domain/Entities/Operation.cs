using CoreBridge.Domain.Enums;

namespace CoreBridge.Domain.Entities;

public sealed class Operation : AuditableEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public OperationType Type { get; set; }
    public OperationStatus Status { get; set; }
    public decimal Total { get; set; }
    public required string Currency { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public bool IsSynthetic { get; set; }
}
