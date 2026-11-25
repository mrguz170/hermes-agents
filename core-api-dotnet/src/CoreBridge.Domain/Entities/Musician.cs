namespace CoreBridge.Domain.Entities;

public sealed class Musician : AuditableEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public required string Name { get; set; }
    public required string Role { get; set; }
    public string? Phone { get; set; }
    public bool IsAuthorizedContact { get; set; }
    public int DisplayOrder { get; set; }
}
