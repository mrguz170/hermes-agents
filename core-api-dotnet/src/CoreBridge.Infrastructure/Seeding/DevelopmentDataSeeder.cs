using CoreBridge.Domain;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Authentication;
using CoreBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Infrastructure.Seeding;

public sealed class DevelopmentDataSeeder(
    CoreBridgeDbContext dbContext,
    DevelopmentSeedOptions options,
    TimeProvider timeProvider)
{
    public static readonly Guid PlatformTenantId = PlatformIds.PlatformTenantId;
    public static readonly Guid ClientZeroId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public static readonly Guid ClientOneId = Guid.Parse("00000000-0000-0000-0000-000000000002");
    public static readonly Guid RockersKumbiaId = Guid.Parse("00000000-0000-0000-0000-000000000010");
    public static readonly Guid RockersKumbiaDemoId = Guid.Parse("00000000-0000-0000-0000-000000000011");

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var apiKey = options.ApiKey.Trim();
        if (apiKey.Length < 32)
            throw new InvalidOperationException("OwnerSeed:ApiKey must contain at least 32 characters.");

        var now = timeProvider.GetUtcNow().ToUniversalTime();
        static string? Clean(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (!await dbContext.Tenants.AnyAsync(x => x.Id == PlatformTenantId, cancellationToken))
            dbContext.Tenants.Add(new Tenant
            {
                Id = PlatformTenantId,
                Name = "Hermes Core",
                Status = TenantStatus.Active,
                MonthlyQuotaAmount = options.OwnerQuotaAmount,
                ContactName = Clean(options.OwnerContactName),
                ContactPhone = Clean(options.OwnerContactPhone),
                ContactEmail = Clean(options.OwnerContactEmail),
                CalendarId = Clean(options.OwnerCalendarId)
            });
        if (options.IncludeSampleData && !await dbContext.Tenants.AnyAsync(x => x.Id == ClientZeroId, cancellationToken))
            dbContext.Tenants.Add(new Tenant { Id = ClientZeroId, Name = "Cliente 0", Status = TenantStatus.Active, MonthlyQuotaAmount = 100m });
        if (options.IncludeSampleData && !await dbContext.Tenants.AnyAsync(x => x.Id == ClientOneId, cancellationToken))
            dbContext.Tenants.Add(new Tenant { Id = ClientOneId, Name = "Cliente 1", Status = TenantStatus.Active, MonthlyQuotaAmount = 200m });

        var hash = ApiKeyHasher.Hash(apiKey);
        if (!await dbContext.ApiKeys.AnyAsync(x => x.KeyHash == hash, cancellationToken))
        {
            dbContext.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = hash,
                Prefix = apiKey[..8],
                Role = ApiKeyRole.OwnerAdmin,
                TenantId = PlatformTenantId,
                CreatedAt = now
            });
        }

        if (options.IncludeSampleData && !await dbContext.Operations.AnyAsync(x => x.TenantId == ClientZeroId, cancellationToken))
        {
            dbContext.Operations.AddRange(
                NewOperation(ClientZeroId, 125.50m, now.AddHours(-3)),
                NewOperation(ClientZeroId, 74.50m, now.AddHours(-2)),
                NewOperation(ClientZeroId, 89.99m, now.AddDays(-1)));
        }

        if (options.IncludeSampleData && !await dbContext.Operations.AnyAsync(x => x.TenantId == ClientOneId, cancellationToken))
        {
            dbContext.Operations.AddRange(
                NewOperation(ClientOneId, 240m, now.AddHours(-4)),
                NewOperation(ClientOneId, 60m, now.AddDays(-1)));
        }

        if (options.IncludeSampleData && !await dbContext.UsageLogs.AnyAsync(x => x.TenantId == ClientZeroId, cancellationToken))
        {
            dbContext.UsageLogs.AddRange(
                NewUsage(ClientZeroId, 1200, 300, 0.012500m, now.AddHours(-2)),
                NewUsage(ClientZeroId, 800, 200, 0.007500m, now.AddDays(-1)));
        }

        if (options.IncludeSampleData && !await dbContext.UsageLogs.AnyAsync(x => x.TenantId == ClientOneId, cancellationToken))
        {
            dbContext.UsageLogs.AddRange(
                NewUsage(ClientOneId, 2500, 600, 0.040000m, now.AddHours(-1)),
                NewUsage(ClientOneId, 1500, 400, 0.010000m, now.AddDays(-1)));
        }

        if (options.IncludeClientCatalog)
        {
            await SeedRockersKumbiaAsync(now, cancellationToken);
            await SeedRockersKumbiaDemoAsync(now, cancellationToken);
        }
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedRockersKumbiaAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!await dbContext.Tenants.AnyAsync(x => x.Id == RockersKumbiaId, cancellationToken))
            dbContext.Tenants.Add(new Tenant { Id = RockersKumbiaId, Name = "Rockers Kumbia", Status = TenantStatus.Active, MonthlyQuotaAmount = 50m });

        var tenantKey = options.TenantApiKey.Trim();
        if (tenantKey.Length >= 32)
        {
            var tenantHash = ApiKeyHasher.Hash(tenantKey);
            if (!await dbContext.ApiKeys.AnyAsync(x => x.KeyHash == tenantHash, cancellationToken))
            {
                dbContext.ApiKeys.Add(new ApiKey
                {
                    Id = Guid.NewGuid(),
                    KeyHash = tenantHash,
                    Prefix = tenantKey[..8],
                    Role = ApiKeyRole.TenantAgent,
                    TenantId = RockersKumbiaId,
                    CreatedAt = now
                });
            }
        }

        var tenantAdminKey = options.TenantAdminApiKey.Trim();
        if (tenantAdminKey.Length >= 32)
        {
            var tenantAdminHash = ApiKeyHasher.Hash(tenantAdminKey);
            if (!await dbContext.ApiKeys.AnyAsync(x => x.KeyHash == tenantAdminHash, cancellationToken))
            {
                dbContext.ApiKeys.Add(new ApiKey
                {
                    Id = Guid.NewGuid(),
                    KeyHash = tenantAdminHash,
                    Prefix = tenantAdminKey[..8],
                    Role = ApiKeyRole.TenantAdmin,
                    TenantId = RockersKumbiaId,
                    CreatedAt = now
                });
            }
        }

        if (!await dbContext.EventTypes.AnyAsync(x => x.TenantId == RockersKumbiaId, cancellationToken))
        {
            dbContext.EventTypes.AddRange(
                new EventType
                {
                    Id = Guid.NewGuid(),
                    TenantId = RockersKumbiaId,
                    Code = "evento_privado",
                    Name = "Evento privado",
                    Description = "Show completo para bodas, XV años y celebraciones privadas.",
                    IncludesText = "Show en vivo de la agrupación, plantilla técnica básica.",
                    BasePriceMxn = 35000m,
                    DurationMinutes = 90,
                    CreatedAt = now
                },
                new EventType
                {
                    Id = Guid.NewGuid(),
                    TenantId = RockersKumbiaId,
                    Code = "baile_sonidero",
                    Name = "Baile sonidero",
                    Description = "Participación en baile sonidero con interacción del público.",
                    IncludesText = "Set sonidero de 2 horas, interacción con sonido del evento.",
                    BasePriceMxn = 45000m,
                    DurationMinutes = 120,
                    CreatedAt = now
                },
                new EventType
                {
                    Id = Guid.NewGuid(),
                    TenantId = RockersKumbiaId,
                    Code = "festival_publico",
                    Name = "Festival / evento público",
                    Description = "Presentación en ferias, festivales y eventos masivos.",
                    IncludesText = "Show formato festival de 75 minutos, riders estándar.",
                    BasePriceMxn = 60000m,
                    DurationMinutes = 75,
                    CreatedAt = now
                },
                new EventType
                {
                    Id = Guid.NewGuid(),
                    TenantId = RockersKumbiaId,
                    Code = "aparicion_medios",
                    Name = "Aparición en medios",
                    Description = "Intervención en programas de TV y medios locales.",
                    IncludesText = "Presentación corta y disponibilidad para entrevista.",
                    BasePriceMxn = 20000m,
                    DurationMinutes = 45,
                    CreatedAt = now
                });
        }

        if (!await dbContext.ZoneSurcharges.AnyAsync(x => x.TenantId == RockersKumbiaId, cancellationToken))
        {
            dbContext.ZoneSurcharges.AddRange(
                new ZoneSurcharge { Id = Guid.NewGuid(), TenantId = RockersKumbiaId, Code = "puebla_local", Name = "Puebla capital", Percent = 0m, CreatedAt = now },
                new ZoneSurcharge { Id = Guid.NewGuid(), TenantId = RockersKumbiaId, Code = "puebla_estado", Name = "Interior del estado de Puebla", Percent = 10m, CreatedAt = now },
                new ZoneSurcharge { Id = Guid.NewGuid(), TenantId = RockersKumbiaId, Code = "foraneo_nacional", Name = "Foráneo nacional", Percent = 25m, CreatedAt = now });
        }

        if (!await dbContext.Musicians.AnyAsync(x => x.TenantId == RockersKumbiaId, cancellationToken))
        {
            dbContext.Musicians.AddRange(
                new Musician { Id = Guid.NewGuid(), TenantId = RockersKumbiaId, Name = "Contacto Directo General", Role = "Comitiva autorizada", Phone = "+52 222 838 1928", IsAuthorizedContact = true, DisplayOrder = 1, CreatedAt = now },
                new Musician { Id = Guid.NewGuid(), TenantId = RockersKumbiaId, Name = "Brenda Torres", Role = "Comitiva autorizada", Phone = "+52 222 836 8411", IsAuthorizedContact = true, DisplayOrder = 2, CreatedAt = now },
                new Musician { Id = Guid.NewGuid(), TenantId = RockersKumbiaId, Name = "Lomi Rodríguez", Role = "Comitiva autorizada", Phone = "+52 222 355 8462", IsAuthorizedContact = true, DisplayOrder = 3, CreatedAt = now },
                new Musician { Id = Guid.NewGuid(), TenantId = RockersKumbiaId, Name = "Oscar Ávalo", Role = "Comitiva autorizada", Phone = "+52 221 382 2581", IsAuthorizedContact = true, DisplayOrder = 4, CreatedAt = now });
        }

        if (!await dbContext.BlockedDates.AnyAsync(x => x.TenantId == RockersKumbiaId, cancellationToken))
        {
            dbContext.BlockedDates.AddRange(
                new BlockedDate { Id = Guid.NewGuid(), TenantId = RockersKumbiaId, Date = DateOnly.FromDateTime(now.UtcDateTime.AddDays(10)), Reason = "Evento ya confirmado", CreatedAt = now },
                new BlockedDate { Id = Guid.NewGuid(), TenantId = RockersKumbiaId, Date = DateOnly.FromDateTime(now.UtcDateTime.AddDays(20)), Reason = "Grabación en medios", CreatedAt = now });
        }
    }

    private async Task SeedRockersKumbiaDemoAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!await dbContext.Tenants.AnyAsync(x => x.Id == RockersKumbiaDemoId, cancellationToken))
            dbContext.Tenants.Add(new Tenant { Id = RockersKumbiaDemoId, Name = "Rockers Kumbia DEMO", Status = TenantStatus.Active, MonthlyQuotaAmount = 10m });

        var demoKey = options.DemoTenantApiKey.Trim();
        if (demoKey.Length >= 32)
        {
            var demoHash = ApiKeyHasher.Hash(demoKey);
            if (!await dbContext.ApiKeys.AnyAsync(x => x.KeyHash == demoHash, cancellationToken))
            {
                dbContext.ApiKeys.Add(new ApiKey
                {
                    Id = Guid.NewGuid(),
                    KeyHash = demoHash,
                    Prefix = demoKey[..8],
                    Role = ApiKeyRole.TenantAgent,
                    TenantId = RockersKumbiaDemoId,
                    CreatedAt = now
                });
            }
        }

        var adminKey = options.DemoAdminApiKey.Trim();
        if (adminKey.Length >= 32)
        {
            var adminHash = ApiKeyHasher.Hash(adminKey);
            if (!await dbContext.ApiKeys.AnyAsync(x => x.KeyHash == adminHash, cancellationToken))
            {
                dbContext.ApiKeys.Add(new ApiKey
                {
                    Id = Guid.NewGuid(),
                    KeyHash = adminHash,
                    Prefix = adminKey[..8],
                    Role = ApiKeyRole.TenantAdmin,
                    TenantId = RockersKumbiaDemoId,
                    CreatedAt = now
                });
            }
        }

        if (!await dbContext.EventTypes.AnyAsync(x => x.TenantId == RockersKumbiaDemoId, cancellationToken))
        {
            dbContext.EventTypes.AddRange(
                new EventType
                {
                    Id = Guid.NewGuid(),
                    TenantId = RockersKumbiaDemoId,
                    Code = "evento_privado",
                    Name = "[DEMO] Evento privado",
                    Description = "Show demo para bodas, XV años y celebraciones privadas.",
                    IncludesText = "Show en vivo de prueba, plantilla técnica básica.",
                    BasePriceMxn = 25000m,
                    DurationMinutes = 90,
                    CreatedAt = now
                },
                new EventType
                {
                    Id = Guid.NewGuid(),
                    TenantId = RockersKumbiaDemoId,
                    Code = "baile_sonidero",
                    Name = "[DEMO] Baile sonidero",
                    Description = "Participación demo en baile sonidero.",
                    IncludesText = "Set sonidero de prueba de 2 horas.",
                    BasePriceMxn = 32000m,
                    DurationMinutes = 120,
                    CreatedAt = now
                },
                new EventType
                {
                    Id = Guid.NewGuid(),
                    TenantId = RockersKumbiaDemoId,
                    Code = "festival_publico",
                    Name = "[DEMO] Festival / evento público",
                    Description = "Presentación demo en ferias, festivales y eventos masivos.",
                    IncludesText = "Show formato festival de prueba.",
                    BasePriceMxn = 42000m,
                    DurationMinutes = 75,
                    CreatedAt = now
                });
        }

        if (!await dbContext.ZoneSurcharges.AnyAsync(x => x.TenantId == RockersKumbiaDemoId, cancellationToken))
        {
            dbContext.ZoneSurcharges.AddRange(
                new ZoneSurcharge { Id = Guid.NewGuid(), TenantId = RockersKumbiaDemoId, Code = "puebla_local", Name = "[DEMO] Puebla capital", Percent = 0m, CreatedAt = now },
                new ZoneSurcharge { Id = Guid.NewGuid(), TenantId = RockersKumbiaDemoId, Code = "puebla_estado", Name = "[DEMO] Interior de Puebla", Percent = 10m, CreatedAt = now },
                new ZoneSurcharge { Id = Guid.NewGuid(), TenantId = RockersKumbiaDemoId, Code = "foraneo_nacional", Name = "[DEMO] Foráneo nacional", Percent = 25m, CreatedAt = now });
        }

        if (!await dbContext.Musicians.AnyAsync(x => x.TenantId == RockersKumbiaDemoId, cancellationToken))
        {
            dbContext.Musicians.AddRange(
                new Musician { Id = Guid.NewGuid(), TenantId = RockersKumbiaDemoId, Name = "[DEMO] Comitiva de prueba", Role = "Comitiva autorizada demo", Phone = null, IsAuthorizedContact = true, DisplayOrder = 1, CreatedAt = now },
                new Musician { Id = Guid.NewGuid(), TenantId = RockersKumbiaDemoId, Name = "[DEMO] Vocalista de prueba", Role = "Voz principal demo", Phone = null, IsAuthorizedContact = false, DisplayOrder = 2, CreatedAt = now });
        }

        if (!await dbContext.BlockedDates.AnyAsync(x => x.TenantId == RockersKumbiaDemoId, cancellationToken))
        {
            dbContext.BlockedDates.AddRange(
                new BlockedDate { Id = Guid.NewGuid(), TenantId = RockersKumbiaDemoId, Date = DateOnly.FromDateTime(now.UtcDateTime.AddDays(7)), Reason = "[DEMO] Fecha ocupada de prueba", CreatedAt = now },
                new BlockedDate { Id = Guid.NewGuid(), TenantId = RockersKumbiaDemoId, Date = DateOnly.FromDateTime(now.UtcDateTime.AddDays(14)), Reason = "[DEMO] Evento confirmado de prueba", CreatedAt = now });
        }
    }

    private static Operation NewOperation(Guid tenantId, decimal total, DateTimeOffset occurredAt) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = tenantId,
        Type = OperationType.Order,
        Status = OperationStatus.Completed,
        Total = total,
        Currency = "USD",
        OccurredAt = occurredAt,
        IsSynthetic = true
    };

    private static UsageLog NewUsage(Guid tenantId, long input, long output, decimal cost, DateTimeOffset occurredAt) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = tenantId,
        Source = "seed",
        Model = "synthetic-model",
        InputTokens = input,
        OutputTokens = output,
        CostAmount = cost,
        OccurredAt = occurredAt,
        IsSynthetic = true
    };
}
