using CoreBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using Testcontainers.PostgreSql;

namespace CoreBridge.Tests;

public sealed class CoreBridgeFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public FakeCalendarEventWriter CalendarWriter { get; } = new();

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18.1")
        .WithDatabase("corebridge_test")
        .WithUsername("corebridge")
        .WithPassword("test-only-password")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _ = Services;
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<CoreBridgeDbContext>().Database.MigrateAsync();
    }

    public async Task ResetDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CoreBridgeDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE platform.cat_api_keys, platform.info_rbac_changes, platform.info_owner_panel_sessions, tenant.info_operations, platform.info_usage_logs, platform.cat_tenants, platform.info_deployments, " +
            "tenant.cat_event_types, tenant.cat_zone_surcharges, tenant.cat_musicians, tenant.info_blocked_dates, tenant.info_booking_drafts, tenant.info_event_requests CASCADE;");
        await dbContext.Database.ExecuteSqlRawAsync(
            "INSERT INTO platform.cat_tenants (id, name, code, status, monthly_quota_amount, monthly_quota_currency) " +
            "VALUES ('00000000-0000-0000-0000-0000000000ff', 'Hermes Core', 'hermes-core', 'Active', 0, 'USD') ON CONFLICT (id) DO NOTHING;");
    }

    public async Task UseDbAsync(Func<CoreBridgeDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<CoreBridgeDbContext>());
    }

    public async Task<McpClient> CreateMcpClientAsync(string apiKey)
    {
        var httpClient = CreateClient();
        httpClient.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(httpClient.BaseAddress!, "/mcp") },
            httpClient);
        return await McpClient.CreateAsync(transport);
    }

    public async Task<HttpResponseMessage> PostEmptyMcpAsync(string? apiKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json")
        };
        if (apiKey is not null) request.Headers.Add("X-Api-Key", apiKey);
        return await CreateClient().SendAsync(request);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:CoreBridge", _postgres.GetConnectionString());
        builder.UseSetting("Reporting:TimeZone", "UTC");
        builder.UseSetting("OwnerSeed:ApiKey", OwnerPilotIntegrationTests.OwnerKey);
        builder.UseSetting("OwnerPanel:LoginPermitLimit", "500");
        builder.ConfigureServices(services =>
            services.AddSingleton<CoreBridge.Application.Booking.ICalendarEventWriter>(CalendarWriter));
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await base.DisposeAsync();
    }
}
