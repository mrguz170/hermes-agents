namespace CoreBridge.Infrastructure.Seeding;

public sealed class DevelopmentSeedOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string TenantApiKey { get; set; } = string.Empty;
    public string TenantAdminApiKey { get; set; } = string.Empty;
    public string DemoTenantApiKey { get; set; } = string.Empty;
    public string DemoAdminApiKey { get; set; } = string.Empty;
    public decimal OwnerQuotaAmount { get; set; } = 20m;
    public string OwnerContactName { get; set; } = string.Empty;
    public string OwnerContactPhone { get; set; } = string.Empty;
    public string OwnerContactEmail { get; set; } = string.Empty;
    public string OwnerCalendarId { get; set; } = string.Empty;
    public bool IncludeSampleData { get; set; } = true;
    public bool IncludeClientCatalog { get; set; } = true;
}
