namespace CoreBridge.Application.Booking;

public interface IBookingApprovalService
{
    Task<SubmittedBookingRequest> SubmitBookingRequestAsync(SubmitBookingRequestInput input, CancellationToken cancellationToken);
    Task<PendingQuoteListResult> GetPendingQuoteRequestsAsync(CancellationToken cancellationToken);
    Task<ApprovedQuoteResult> ApproveQuoteRequestAsync(string folio, decimal? adjustedTotalMxn, string? notes, CancellationToken cancellationToken);
    Task<RejectedQuoteResult> RejectQuoteRequestAsync(string folio, string? notes, CancellationToken cancellationToken);
    Task<AcceptedQuoteResult> AcceptApprovedQuoteAsync(string folio, string confirmationCode, CancellationToken cancellationToken);
    Task<BookingStatusResult> GetBookingStatusAsync(string folio, CancellationToken cancellationToken);
    Task<PendingCalendarListResult> GetPendingCalendarConfirmationsAsync(CancellationToken cancellationToken);
    Task<CalendarConfirmedResult> ConfirmCalendarEventAsync(string folio, CancellationToken cancellationToken);
    Task<CalendarRejectedResult> RejectCalendarEventAsync(string folio, string? notes, CancellationToken cancellationToken);
}
