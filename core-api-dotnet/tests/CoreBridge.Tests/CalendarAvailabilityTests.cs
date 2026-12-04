using CoreBridge.Application.Booking;

namespace CoreBridge.Tests;

public sealed class CalendarAvailabilityTests
{
    [Fact]
    public void ParseWindowConvertsTenantLocalDayAndTimesToUtc()
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

        var (startAt, endAt, dayStartAt, dayEndAt) = CalendarAvailability.ParseWindow("2027-03-15", "00:30", "01:30", timeZone);

        Assert.Equal(new DateTimeOffset(2027, 3, 15, 6, 30, 0, TimeSpan.Zero), startAt);
        Assert.Equal(new DateTimeOffset(2027, 3, 15, 7, 30, 0, TimeSpan.Zero), endAt);
        Assert.Equal(new DateTimeOffset(2027, 3, 15, 6, 0, 0, TimeSpan.Zero), dayStartAt);
        Assert.Equal(new DateTimeOffset(2027, 3, 16, 6, 0, 0, TimeSpan.Zero), dayEndAt);
    }

    [Theory]
    [InlineData(18, 20, true)]
    [InlineData(20, 21, true)]
    [InlineData(21, 22, false)]
    [InlineData(16, 19, false)]
    [InlineData(17, 22, true)]
    public void HasConflictUsesStrictOverlap(int eventStartHour, int eventEndHour, bool expected)
    {
        var requestedStart = new DateTimeOffset(2027, 3, 15, 19, 0, 0, TimeSpan.Zero);
        var requestedEnd = new DateTimeOffset(2027, 3, 15, 21, 0, 0, TimeSpan.Zero);
        var eventInfo = new CalendarEventInfo("event", "ocupado", string.Empty, string.Empty,
            new DateTimeOffset(2027, 3, 15, eventStartHour, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 3, 15, eventEndHour, 0, 0, TimeSpan.Zero),
            string.Empty, "confirmed");

        Assert.Equal(expected, CalendarAvailability.HasConflict([eventInfo], requestedStart, requestedEnd));
    }

    [Fact]
    public void HasConflictIgnoresCancelledEvents()
    {
        var requestedStart = new DateTimeOffset(2027, 3, 15, 19, 0, 0, TimeSpan.Zero);
        var requestedEnd = new DateTimeOffset(2027, 3, 15, 21, 0, 0, TimeSpan.Zero);
        var eventInfo = new CalendarEventInfo("event", "cancelado", string.Empty, string.Empty,
            requestedStart, requestedEnd, string.Empty, "cancelled");

        Assert.False(CalendarAvailability.HasConflict([eventInfo], requestedStart, requestedEnd));
    }
}
