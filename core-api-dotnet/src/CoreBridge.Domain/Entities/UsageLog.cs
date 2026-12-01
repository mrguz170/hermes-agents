namespace CoreBridge.Domain.Entities;

public sealed class UsageLog : AuditableEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public required string Source { get; set; }
    public string? ExternalKey { get; set; }
    public required string Model { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public decimal CostAmount { get; set; }
    public string CostCurrency { get; set; } = "USD";
    public DateTimeOffset OccurredAt { get; set; }
    public bool IsSynthetic { get; set; }
}
