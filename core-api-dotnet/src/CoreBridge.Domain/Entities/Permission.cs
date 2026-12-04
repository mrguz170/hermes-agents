using CoreBridge.Domain.Enums;

namespace CoreBridge.Domain.Entities;

public sealed class Permission : AuditableEntity
{
    public Guid Id { get; set; }
    public required string Code { get; set; }
    public required string Resource { get; set; }
    public required string Action { get; set; }
    public PermissionScope Scope { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsSystem { get; set; }
}
