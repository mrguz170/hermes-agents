namespace CoreBridge.Infrastructure.Seeding;

public sealed class DevelopmentSeedOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string TenantApiKey { get; set; } = string.Empty;
    public string DemoTenantApiKey { get; set; } = string.Empty;
    public string DemoAdminApiKey { get; set; } = string.Empty;
}
