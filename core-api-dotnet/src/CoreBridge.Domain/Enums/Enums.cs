namespace CoreBridge.Domain.Enums;

public enum TenantStatus
{
    Active = 1,
    Paused = 2
}

public enum ApiKeyRole
{
    OwnerAdmin = 1,
    TenantAgent = 2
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
    Expired = 3
}

public enum EventRequestStatus
{
    PendingGestion = 1
}
