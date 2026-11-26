using CoreBridge.Api.Health;
using CoreBridge.Api.Middleware;
using CoreBridge.Api.Tools;
using CoreBridge.Application.Auditing;
using CoreBridge.Application.Authentication;
using CoreBridge.Application.Booking;
using CoreBridge.Application.Reporting;
using CoreBridge.Infrastructure.Authentication;
using CoreBridge.Infrastructure.Booking;
using CoreBridge.Infrastructure.Persistence;
using CoreBridge.Infrastructure.Reporting;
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
builder.Services.AddSingleton(builder.Configuration.GetSection("QuotePdf").Get<QuotePdfOptions>() ?? new QuotePdfOptions());
builder.Services.AddScoped<IRequestIdentityAccessor, RequestIdentityAccessor>();
builder.Services.AddScoped<IAuditActor, RequestAuditActor>();
builder.Services.AddScoped<IApiKeyAuthenticator, ApiKeyAuthenticator>();
builder.Services.AddScoped<IOwnerReportingQueries, OwnerReportingQueries>();
builder.Services.AddScoped<IOwnerReportingService, OwnerReportingService>();
builder.Services.AddScoped<IBookingStore, BookingStore>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IBookingApprovalService, BookingApprovalService>();
builder.Services.AddScoped<ICalendarEventWriter, GoogleCalendarEventWriter>();
builder.Services.AddScoped<IQuotePdfService, QuotePdfService>();
builder.Services.AddSingleton<IQuotePdfRenderer, QuestPdfQuoteRenderer>();
builder.Services.AddScoped<DevelopmentDataSeeder>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks()
    .AddCheck("live", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddCheck<PostgreSqlReadinessHealthCheck>("postgresql", tags: ["ready"]);
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
    .WithTools<OwnerReportingTools>()
    .WithTools<ClientBookingTools>()
    .WithTools<TenantAdminTools>();

var app = builder.Build();

if (args.Contains("--seed-only", StringComparer.OrdinalIgnoreCase))
{
    if (!app.Environment.IsDevelopment())
        throw new InvalidOperationException("Development seed can only run in the Development environment.");

    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<CoreBridgeDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<DevelopmentDataSeeder>().SeedAsync();
    await RecordDeploymentAsync(app);
    return;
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

app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/mcp") || context.Request.Path.StartsWithSegments("/quotes"),
    branch => branch.UseMiddleware<ApiKeyAuthMiddleware>());

app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = check => check.Tags.Contains("live") });
app.MapHealthChecks("/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapMcp("/mcp");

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

app.Run();

public partial class Program
{
}
