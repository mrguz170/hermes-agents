using CoreBridge.Domain.Enums;

namespace CoreBridge.Domain.Entities;

public sealed class ApiKey : AuditableEntity
{
    public Guid Id { get; set; }
    public required string KeyHash { get; set; }
    public required string Prefix { get; set; }
    public ApiKeyRole Role { get; set; }
    public ApiKeyAudience Audience { get; set; }
    public Guid RoleId { get; set; }
    public Role? RoleDefinition { get; set; }
    public Guid? TenantId { get; set; }
    public Tenant? Tenant { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
