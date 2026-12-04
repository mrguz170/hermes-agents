namespace CoreBridge.Domain.Entities;

public sealed class Role : AuditableEntity
{
    public Guid Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsSystem { get; set; }
}
