using System.ComponentModel;
using CoreBridge.Application.Reporting;
using ModelContextProtocol.Server;

namespace CoreBridge.Api.Tools;

[McpServerToolType]
public sealed class OwnerReportingTools(IOwnerReportingService reportingService)
{
    [McpServerTool(
        Name = "get_daily_orders",
        Title = "Pedidos diarios por cliente",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Obtiene cantidad de operaciones completadas (pedidos y apartados) por tenant para una fecha, con totales por moneda.")]
    public Task<DailyOrdersReport> GetDailyOrdersAsync(
        [Description("Fecha opcional en formato yyyy-MM-dd. Por defecto se usa hoy en la zona horaria configurada.")] string? date = null,
        CancellationToken cancellationToken = default) =>
        reportingService.GetDailyOrdersAsync(date, cancellationToken);

    [McpServerTool(
        Name = "get_usage",
        Title = "Consumo mensual por cliente",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Obtiene tokens, costo, cuota y porcentaje utilizado por tenant para un mes. Los datos importados de OpenRouter son reales; IsSynthetic indica si sólo hay datos semilla.")]
    public Task<UsageReport> GetUsageAsync(
        [Description("Mes opcional en formato yyyy-MM. Por defecto se usa el mes actual en la zona horaria configurada.")] string? month = null,
        CancellationToken cancellationToken = default) =>
        reportingService.GetUsageAsync(month, cancellationToken);
}
