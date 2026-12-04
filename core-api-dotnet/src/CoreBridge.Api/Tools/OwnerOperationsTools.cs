using System.ComponentModel;
using CoreBridge.Application.Operations;
using ModelContextProtocol.Server;

namespace CoreBridge.Api.Tools;

[McpServerToolType]
public sealed class OwnerOperationsTools(IOwnerOperationsService operationsService)
{
    [McpServerTool(Name = "get_booking_funnel", Title = "Funnel operativo de booking", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Obtiene un snapshot agregado del funnel de booking por tenant, con pendientes redacted y sin contactos ni identificadores internos.")]
    public Task<BookingFunnelResult> GetBookingFunnelAsync(
        [Description("Fecha inicial opcional yyyy-MM-dd; por defecto 30 días antes de endDate.")] string? startDate = null,
        [Description("Fecha final opcional yyyy-MM-dd; por defecto hoy.")] string? endDate = null,
        [Description("Código público opcional del tenant, por ejemplo rockers. Nunca uses GUID.")] string? tenantCode = null,
        [Description("Si es true incluye hasta 20 pendientes por tenant sin datos de contacto.")] bool includePendingItems = false,
        CancellationToken cancellationToken = default) =>
        operationsService.GetBookingFunnelAsync(startDate, endDate, tenantCode, includePendingItems, cancellationToken);

    [McpServerTool(Name = "find_booking", Title = "Trazabilidad de booking por folio", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Busca un booking por folio y devuelve etapa, estado, fechas y link de Calendar sin exponer contacto del solicitante.")]
    public Task<BookingTraceResult> FindBookingAsync(
        [Description("Folio público del booking.")] string folio,
        CancellationToken cancellationToken = default) =>
        operationsService.FindBookingAsync(folio, cancellationToken);

    [McpServerTool(Name = "get_tenant_inventory", Title = "Inventario de tenants", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Obtiene configuración, conteos de catálogo, estado de keys por prefijo y problemas de configuración de tenants, sin secretos ni identificadores internos.")]
    public Task<TenantInventoryResult> GetTenantInventoryAsync(
        [Description("Código público opcional del tenant. Nunca uses GUID.")] string? tenantCode = null,
        CancellationToken cancellationToken = default) =>
        operationsService.GetTenantInventoryAsync(tenantCode, cancellationToken);
}
