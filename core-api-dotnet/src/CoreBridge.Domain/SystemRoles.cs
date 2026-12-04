namespace CoreBridge.Domain;

public static class SystemRoles
{
    public const string OwnerAdminCode = "owner_admin";
    public const string TenantAgentCode = "tenant_agent";
    public const string TenantAdminCode = "tenant_admin";

    public static readonly Guid OwnerAdminId = Guid.Parse("10000000-0000-0000-0000-000000000101");
    public static readonly Guid TenantAgentId = Guid.Parse("10000000-0000-0000-0000-000000000102");
    public static readonly Guid TenantAdminId = Guid.Parse("10000000-0000-0000-0000-000000000103");
}
