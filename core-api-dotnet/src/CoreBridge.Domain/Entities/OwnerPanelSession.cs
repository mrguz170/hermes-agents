namespace CoreBridge.Domain.Entities;

public sealed class OwnerPanelSession : AuditableEntity
{
    public Guid Id { get; set; }
    public required string TokenHash { get; set; }
    public required string CsrfTokenHash { get; set; }
    public Guid ApiKeyId { get; set; }
    public ApiKey? ApiKey { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
