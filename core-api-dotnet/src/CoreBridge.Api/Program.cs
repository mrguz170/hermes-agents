using System.Threading.RateLimiting;
using CoreBridge.Api.Health;
using CoreBridge.Api.Middleware;
using CoreBridge.Api.OwnerPanel;
using CoreBridge.Api.Tools;
using CoreBridge.Api.Usage;
using CoreBridge.Application.Auditing;
using CoreBridge.Application.Authentication;
using CoreBridge.Application.Booking;
using CoreBridge.Application.Reporting;
using CoreBridge.Application.Operations;
using CoreBridge.Application.OwnerPanel;
using CoreBridge.Application.Rbac;
using CoreBridge.Infrastructure.Authentication;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Booking;
using CoreBridge.Infrastructure.Intake;
using CoreBridge.Infrastructure.OwnerPanel;
using CoreBridge.Infrastructure.Persistence;
using CoreBridge.Infrastructure.Reporting;
using CoreBridge.Infrastructure.Rbac;
using CoreBridge.Infrastructure.Operations;
using CoreBridge.Infrastructure.Seeding;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("CoreBridge")
    ?? throw new InvalidOperationException("ConnectionStrings:CoreBridge is required.");

builder.Services.AddDbContext<CoreBridgeDbContext>(options =>
    options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(builder.Configuration.GetSection("Reporting").Get<ReportingOptions>() ?? new ReportingOptions());
builder.Services.AddSingleton(builder.Configuration.GetSection("OwnerSeed").Get<DevelopmentSeedOptions>() ?? new DevelopmentSeedOptions());
builder.Services.AddSingleton(builder.Configuration.GetSection("Booking").Get<BookingOptions>() ?? new BookingOptions());
builder.Services.AddSingleton(builder.Configuration.GetSection("GoogleCalendar").Get<GoogleCalendarOptions>() ?? new GoogleCalendarOptions());
builder.Services.AddSingleton(builder.Configuration.GetSection("OpenRouterUsage").Get<OpenRouterUsageOptions>() ?? new OpenRouterUsageOptions());
var ownerPanelOptions = builder.Configuration.GetSection("OwnerPanel").Get<OwnerPanelOptions>() ?? new OwnerPanelOptions();
builder.Services.AddSingleton(ownerPanelOptions);
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy(OwnerPanelEndpoints.LoginRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = ownerPanelOptions.LoginPermitLimit,
                Window = TimeSpan.FromMinutes(ownerPanelOptions.LoginWindowMinutes),
                QueueLimit = 0
            }));
});
builder.Services.AddHttpClient<IOpenRouterActivitySource, OpenRouterActivitySource>();
builder.Services.AddScoped<IOpenRouterUsageImporter, OpenRouterUsageImporter>();
builder.Services.AddHostedService<OpenRouterUsageImportWorker>();
builder.Services.AddScoped<IRequestIdentityAccessor, RequestIdentityAccessor>();
builder.Services.AddScoped<IAuditActor, RequestAuditActor>();
builder.Services.AddScoped<IApiKeyAuthenticator, ApiKeyAuthenticator>();
builder.Services.AddScoped<IPermissionAuthorizer, PermissionAuthorizer>();
builder.Services.AddScoped<IRbacAdminService, RbacAdminService>();
builder.Services.AddScoped<IOwnerPanelSessionService, OwnerPanelSessionService>();
builder.Services.AddScoped<IOwnerOperationsService, OwnerOperationsService>();
builder.Services.AddScoped<IOwnerReportingQueries, OwnerReportingQueries>();
builder.Services.AddScoped<IOwnerReportingService, OwnerReportingService>();
builder.Services.AddScoped<IBookingStore, BookingStore>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IBookingApprovalService, BookingApprovalService>();
builder.Services.AddScoped<ICalendarEventWriter, GoogleCalendarEventWriter>();
builder.Services.AddScoped<CoreBridge.Application.Calendar.ICalendarAgendaService, CoreBridge.Application.Calendar.CalendarAgendaService>();
builder.Services.AddScoped<IQuotePdfService, QuotePdfService>();
builder.Services.AddSingleton<IQuotePdfRenderer, QuestPdfQuoteRenderer>();
builder.Services.AddScoped<DevelopmentDataSeeder>();
builder.Services.AddScoped<IntakeImportService>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks()
    .AddCheck("live", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddCheck<PostgreSqlReadinessHealthCheck>("postgresql", tags: ["ready"]);
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
    .WithTools<OwnerReportingTools>()
    .WithTools<OwnerOperationsTools>()
    .WithTools<ClientBookingTools>()
    .WithTools<TenantAdminTools>()
    .WithTools<CalendarAgendaTools>();

var app = builder.Build();

if (args.Contains("--import-intake", StringComparer.OrdinalIgnoreCase))
{
    string? ArgValue(string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    var tenantIdArg = ArgValue("--tenant-id");
    var inputDirArg = ArgValue("--input-dir");
    var tenantNameArg = ArgValue("--tenant-name");
    if (!Guid.TryParse(tenantIdArg, out var tenantId))
    {
        Console.Error.WriteLine("Uso: --import-intake --tenant-id <guid> --input-dir <ruta-csvs> [--tenant-name <nombre-si-es-nuevo>]");
        return 2;
    }
    if (string.IsNullOrWhiteSpace(inputDirArg) || !Directory.Exists(inputDirArg))
    {
        Console.Error.WriteLine($"El directorio de entrada no existe: '{inputDirArg}'.");
        return 2;
    }

    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CoreBridgeDbContext>();
    await db.Database.MigrateAsync();

    if (!await db.Tenants.AnyAsync(x => x.Id == tenantId))
    {
        if (string.IsNullOrWhiteSpace(tenantNameArg))
        {
            Console.Error.WriteLine($"El tenant '{tenantId}' no existe; proporciona --tenant-name para crearlo.");
            return 2;
        }
        db.Tenants.Add(new Tenant
        {
            Id = tenantId,
            Name = tenantNameArg.Trim(),
            Status = TenantStatus.Active,
            MonthlyQuotaAmount = 0m,
            CreatedAt = TimeProvider.System.GetUtcNow(),
            CreatedBy = "intake-migrator"
        });
        await db.SaveChangesAsync();
        Console.WriteLine($"Tenant creado: {tenantNameArg.Trim()} ({tenantId}).");
    }

    var importer = scope.ServiceProvider.GetRequiredService<IntakeImportService>();
    var report = await importer.ImportAsync(tenantId, inputDirArg);
    foreach (var line in report.ToLines())
        Console.WriteLine(line);
    return report.Success ? 0 : 1;
}

if (args.Contains("--seed-only", StringComparer.OrdinalIgnoreCase))
{
    if (!app.Environment.IsDevelopment())
        throw new InvalidOperationException("Development seed can only run in the Development environment.");

    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<CoreBridgeDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<DevelopmentDataSeeder>().SeedAsync();
    await RecordDeploymentAsync(app);
    return 0;
}

await RecordDeploymentAsync(app);

static async Task RecordDeploymentAsync(WebApplication app)
{
    try
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CoreBridgeDbContext>();
        db.Deployments.Add(new CoreBridge.Domain.Entities.Deployment
        {
            Hostname = Environment.MachineName,
            Environment = app.Environment.EnvironmentName,
            AppVersion = typeof(Program).Assembly.GetName().Version?.ToString() ?? "unknown",
            StartedAt = TimeProvider.System.GetUtcNow()
        });
        await db.SaveChangesAsync();
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Could not record deployment info.");
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();

app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/mcp") || context.Request.Path.StartsWithSegments("/quotes"),
    branch => branch.UseMiddleware<ApiKeyAuthMiddleware>());

app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/owner/api"),
    branch => branch.UseMiddleware<OwnerPanelAuthMiddleware>());

app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = check => check.Tags.Contains("live") });
app.MapHealthChecks("/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapMcp("/mcp");
app.MapOwnerPanelEndpoints();

app.MapGet("/quotes/{folio}/pdf", async (string folio, IQuotePdfService pdfService, CancellationToken cancellationToken) =>
{
    try
    {
        var bytes = await pdfService.GenerateQuotePdfAsync(folio, cancellationToken);
        return Results.File(bytes, "application/pdf", $"cotizacion-{folio}.pdf");
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

await app.RunAsync();
return 0;

public partial class Program
{
}
