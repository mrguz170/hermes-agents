using CoreBridge.Domain;

namespace CoreBridge.Application.Calendar;

public enum CalendarResolution
{
    TenantCalendar,
    PlatformFallback,
    Missing
}

public static class CalendarIdResolver
{
    public static CalendarResolution Resolve(Guid tenantId, string? tenantCalendarId, string? globalFallbackCalendarId, out string? calendarId)
    {
        if (!string.IsNullOrWhiteSpace(tenantCalendarId))
        {
            calendarId = tenantCalendarId.Trim();
            return CalendarResolution.TenantCalendar;
        }

        if (tenantId == PlatformIds.PlatformTenantId && !string.IsNullOrWhiteSpace(globalFallbackCalendarId))
        {
            calendarId = globalFallbackCalendarId.Trim();
            return CalendarResolution.PlatformFallback;
        }

        calendarId = null;
        return CalendarResolution.Missing;
    }
}
