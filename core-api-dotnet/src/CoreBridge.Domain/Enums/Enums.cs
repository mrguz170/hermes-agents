namespace CoreBridge.Domain.Enums;

public enum TenantStatus
{
    Active = 1,
    Paused = 2
}

public enum ApiKeyRole
{
    OwnerAdmin = 1,
    TenantAgent = 2,
    TenantAdmin = 3
}

public enum ApiKeyAudience
{
    Platform = 1,
    TenantPublic = 2,
    TenantInternal = 3
}

public enum PermissionScope
{
    Tenant = 1,
    Platform = 2
}

public enum OperationType
{
    Order = 1,
    Booking = 2
}

public enum OperationStatus
{
    Completed = 1
}

public enum BookingDraftStatus
{
    Pending = 1,
    Confirmed = 2,
    Expired = 3,
    PendingOwnerReview = 4,
    QuoteApproved = 5,
    QuoteRejected = 6,
    ClientAccepted = 7
}

public enum EventRequestStatus
{
    PendingGestion = 1,
    PendingCalendarConfirmation = 2,
    CalendarConfirmed = 3,
    CalendarRejected = 4
}
