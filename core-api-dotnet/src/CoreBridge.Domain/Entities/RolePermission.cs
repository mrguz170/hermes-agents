namespace CoreBridge.Domain.Entities;

public sealed class RolePermission : AuditableEntity
{
    public Guid Id { get; set; }
    public Guid RoleId { get; set; }
    public Role? Role { get; set; }
    public Guid PermissionId { get; set; }
    public Permission? Permission { get; set; }
}
