using CoreBridge.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Tests;

public sealed class DevelopmentSeedTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    [Fact]
    public async Task RockersCatalogSeedIsIdempotentAndDoesNotCreateDemoTenant()
    {
        const string ownerKey = "owner-seed-test-key-0123456789abcdef0123456789";
        const string tenantKey = "tenant-seed-test-key-0123456789abcdef0123456789";

        await factory.ResetDatabaseAsync();
        await SeedAsync(ownerKey, tenantKey);
        await SeedAsync(ownerKey, tenantKey);

        await factory.UseDbAsync(async db =>
        {
            var rockers = await db.Tenants.SingleAsync(x => x.Id == DevelopmentDataSeeder.RockersKumbiaId);
            Assert.Equal("rockers", rockers.Code);

            Assert.Equal(1, await db.ApiKeys.CountAsync(x => x.TenantId == DevelopmentDataSeeder.RockersKumbiaId));
            Assert.Equal(4, await db.EventTypes.CountAsync(x => x.TenantId == DevelopmentDataSeeder.RockersKumbiaId));
            Assert.Equal(3, await db.ZoneSurcharges.CountAsync(x => x.TenantId == DevelopmentDataSeeder.RockersKumbiaId));
            Assert.Equal(4, await db.Musicians.CountAsync(x => x.TenantId == DevelopmentDataSeeder.RockersKumbiaId));
            Assert.False(await db.Tenants.AnyAsync(x => x.Code == "rockers-demo" || x.Name.Contains("[DEMO]")));
        });
    }

    private async Task SeedAsync(string ownerKey, string tenantKey)
    {
        await factory.UseDbAsync(async db =>
        {
            var seeder = new DevelopmentDataSeeder(
                db,
                new DevelopmentSeedOptions { ApiKey = ownerKey, TenantApiKey = tenantKey },
                TimeProvider.System);
            await seeder.SeedAsync();
        });
    }
}
