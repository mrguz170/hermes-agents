namespace CoreBridge.Domain.Entities;

public abstract class AuditableEntity
{
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string CreatedBy { get; set; } = "sistema";
    public string? UpdatedBy { get; set; }
}
