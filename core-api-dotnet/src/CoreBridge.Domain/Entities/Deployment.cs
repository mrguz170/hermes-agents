namespace CoreBridge.Domain.Entities;

public sealed class Deployment : AuditableEntity
{
    public Guid Id { get; set; }
    public required string Hostname { get; set; }
    public required string Environment { get; set; }
    public required string AppVersion { get; set; }
    public DateTimeOffset StartedAt { get; set; }
}
