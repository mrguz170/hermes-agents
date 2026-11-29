namespace CoreBridge.Infrastructure.Seeding;

public sealed class DevelopmentSeedOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string TenantApiKey { get; set; } = string.Empty;
    public string TenantAdminApiKey { get; set; } = string.Empty;
    public string DemoTenantApiKey { get; set; } = string.Empty;
    public string DemoAdminApiKey { get; set; } = string.Empty;
    public string DemoBrandLogoPath { get; set; } = string.Empty;
    public string DemoBrandAccentColor { get; set; } = string.Empty;
    public bool IncludeSampleData { get; set; } = true;
    public bool IncludeClientCatalog { get; set; } = true;
}
