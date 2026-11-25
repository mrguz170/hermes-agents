using CoreBridge.Domain.Entities;
using CoreBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreBridge.Tests;

public sealed class AuditConventionsTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    [Fact]
    public async Task EveryMappedEntityInheritsAuditableEntity()
    {
        await factory.UseDbAsync(db =>
        {
            var entityTypes = db.Model.GetEntityTypes()
                .Where(x => x.BaseType is null)
                .Select(x => x.ClrType)
                .ToList();

            Assert.NotEmpty(entityTypes);
            foreach (var type in entityTypes)
            {
                Assert.True(
                    typeof(AuditableEntity).IsAssignableFrom(type),
                    $"{type.Name} no hereda de AuditableEntity — toda tabla de aplicación debe llevar auditoría.");
            }
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task EveryMappedEntityHasIsActiveQueryFilter()
    {
        await factory.UseDbAsync(db =>
        {
            foreach (var entityType in db.Model.GetEntityTypes().Where(x => x.BaseType is null))
            {
                var filters = entityType.GetDeclaredQueryFilters();
                Assert.NotEmpty(filters);
                Assert.Contains(filters, f => f.Expression.Body.ToString()!.Contains("IsActive"));
            }
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task SoftDeactivatedRowsAreInvisibleToQueries()
    {
        await factory.ResetDatabaseAsync();
        var tenantId = Guid.NewGuid();
        await factory.UseDbAsync(async db =>
        {
            db.Tenants.Add(new Tenant { Id = tenantId, Name = "TestSoftDelete", Status = Domain.Enums.TenantStatus.Active, MonthlyQuotaUsd = 10m });
            db.EventTypes.Add(new EventType
            {
                Id = Guid.NewGuid(), TenantId = tenantId, Code = "hidden", Name = "Oculto",
                Description = "d", IncludesText = "i", BasePriceMxn = 1m, DurationMinutes = 1, IsActive = false
            });
            await db.SaveChangesAsync();
        });
        await factory.UseDbAsync(async db =>
        {
            Assert.Equal(0, await db.EventTypes.CountAsync(x => x.Code == "hidden"));
            Assert.Equal(1, await db.EventTypes.IgnoreQueryFilters().CountAsync(x => x.Code == "hidden"));
        });
    }
}
