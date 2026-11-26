using CoreBridge.Application.Booking;
using CoreBridge.Domain.Entities;
using CoreBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Infrastructure.Booking;

public sealed class BookingStore(CoreBridgeDbContext dbContext) : IBookingStore
{
    public async Task<IReadOnlyList<EventType>> GetEventTypesAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await dbContext.EventTypes.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Musician>> GetMusiciansAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await dbContext.Musicians.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.DisplayOrder)
            .ToListAsync(cancellationToken);

    public async Task<ZoneSurcharge?> GetZoneSurchargeAsync(Guid tenantId, string code, CancellationToken cancellationToken) =>
        await dbContext.ZoneSurcharges.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Code == code, cancellationToken);

    public async Task<BlockedDate?> GetBlockedDateAsync(Guid tenantId, DateOnly date, CancellationToken cancellationToken) =>
        await dbContext.BlockedDates.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Date == date, cancellationToken);

    public async Task<BookingDraft?> FindDraftByFolioAsync(Guid tenantId, string folio, CancellationToken cancellationToken) =>
        await dbContext.BookingDrafts
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Folio == folio, cancellationToken);

    public async Task<TenantBranding?> GetTenantBrandingAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await dbContext.Tenants.AsNoTracking().Where(x => x.Id == tenantId)
            .Select(x => new TenantBranding(x.Name, x.BrandAccentColor, x.BrandLogo))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<EventRequest?> FindEventRequestByFolioAsync(Guid tenantId, string folio, CancellationToken cancellationToken) =>
        await dbContext.EventRequests.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Folio == folio, cancellationToken);

    public async Task SaveDraftAsync(BookingDraft draft, CancellationToken cancellationToken)
    {
        if (dbContext.Entry(draft).State == EntityState.Detached)
            dbContext.BookingDrafts.Add(draft);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task ConfirmAsync(BookingDraft draft, EventRequest request, Operation operation, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        draft.Status = Domain.Enums.BookingDraftStatus.Confirmed;
        dbContext.EventRequests.Add(request);
        dbContext.Operations.Add(operation);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BookingDraft>> GetDraftsByStatusAsync(Guid tenantId, Domain.Enums.BookingDraftStatus status, CancellationToken cancellationToken) =>
        await dbContext.BookingDrafts.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Status == status)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<EventRequest>> GetEventRequestsByStatusAsync(Guid tenantId, Domain.Enums.EventRequestStatus status, CancellationToken cancellationToken) =>
        await dbContext.EventRequests.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Status == status)
            .OrderBy(x => x.ConfirmedAt)
            .ToListAsync(cancellationToken);

    public async Task AcceptQuoteAsync(BookingDraft draft, EventRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        dbContext.BookingDrafts.Update(draft);
        dbContext.EventRequests.Add(request);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task ConfirmCalendarAsync(EventRequest request, Operation operation, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        dbContext.EventRequests.Update(request);
        dbContext.Operations.Add(operation);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SaveEventRequestAsync(EventRequest request, CancellationToken cancellationToken)
    {
        if (dbContext.Entry(request).State == EntityState.Detached)
            dbContext.EventRequests.Update(request);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
