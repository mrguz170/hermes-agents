namespace CoreBridge.Domain.Entities;

public sealed class RbacChange : AuditableEntity
{
    public Guid Id { get; set; }
    public required string ChangeType { get; set; }
    public Guid? RoleId { get; set; }
    public Role? Role { get; set; }
    public Guid? PermissionId { get; set; }
    public Permission? Permission { get; set; }
    public Guid? ApiKeyId { get; set; }
    public ApiKey? ApiKey { get; set; }
    public required string Reason { get; set; }
    public string Details { get; set; } = string.Empty;
}
