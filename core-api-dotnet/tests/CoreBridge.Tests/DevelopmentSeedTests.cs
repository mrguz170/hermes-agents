using CoreBridge.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Tests;

public sealed class DevelopmentSeedTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    [Fact]
    public async Task RockersDemoSeedIsSeparateSyntheticAndIdempotent()
    {
        const string ownerKey = "owner-seed-test-key-0123456789abcdef0123456789";
        const string tenantKey = "tenant-seed-test-key-0123456789abcdef0123456789";
        const string demoKey = "demo-seed-test-key-0123456789abcdef0123456789ab";

        await factory.ResetDatabaseAsync();
        await SeedAsync(ownerKey, tenantKey, demoKey);
        await SeedAsync(ownerKey, tenantKey, demoKey);

        await factory.UseDbAsync(async db =>
        {
            var demoTenant = await db.Tenants.SingleAsync(x => x.Id == DevelopmentDataSeeder.RockersKumbiaDemoId);
            Assert.Equal("Rockers Kumbia DEMO", demoTenant.Name);
            Assert.NotEqual(DevelopmentDataSeeder.RockersKumbiaId, demoTenant.Id);

            Assert.Equal(1, await db.ApiKeys.CountAsync(x => x.TenantId == DevelopmentDataSeeder.RockersKumbiaDemoId));
            Assert.Equal(3, await db.EventTypes.CountAsync(x => x.TenantId == DevelopmentDataSeeder.RockersKumbiaDemoId));
            Assert.Equal(3, await db.ZoneSurcharges.CountAsync(x => x.TenantId == DevelopmentDataSeeder.RockersKumbiaDemoId));
            Assert.Equal(2, await db.Musicians.CountAsync(x => x.TenantId == DevelopmentDataSeeder.RockersKumbiaDemoId));
            Assert.Equal(2, await db.BlockedDates.CountAsync(x => x.TenantId == DevelopmentDataSeeder.RockersKumbiaDemoId));

            var demoNames = await db.EventTypes
                .Where(x => x.TenantId == DevelopmentDataSeeder.RockersKumbiaDemoId)
                .Select(x => x.Name)
                .ToListAsync();
            Assert.All(demoNames, name => Assert.StartsWith("[DEMO]", name));

            var demoPhones = await db.Musicians
                .Where(x => x.TenantId == DevelopmentDataSeeder.RockersKumbiaDemoId)
                .Select(x => x.Phone)
                .ToListAsync();
            Assert.All(demoPhones, Assert.Null);
        });
    }

    private async Task SeedAsync(string ownerKey, string tenantKey, string demoKey)
    {
        await factory.UseDbAsync(async db =>
        {
            var seeder = new DevelopmentDataSeeder(
                db,
                new DevelopmentSeedOptions { ApiKey = ownerKey, TenantApiKey = tenantKey, DemoTenantApiKey = demoKey },
                TimeProvider.System);
            await seeder.SeedAsync();
        });
    }
}
