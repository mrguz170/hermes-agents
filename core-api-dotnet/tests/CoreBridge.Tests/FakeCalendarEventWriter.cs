using CoreBridge.Application.Booking;

namespace CoreBridge.Tests;

public sealed class FakeCalendarEventWriter : ICalendarEventWriter
{
    public int CallCount { get; private set; }
    public CalendarEventInput? LastInput { get; private set; }

    public void Reset()
    {
        CallCount = 0;
        LastInput = null;
    }

    public Task<CalendarEventResult> CreateEventAsync(CalendarEventInput input, CancellationToken cancellationToken)
    {
        CallCount++;
        LastInput = input;
        var id = $"fake-event-{CallCount}";
        return Task.FromResult(new CalendarEventResult(id, $"https://calendar.example.test/{id}"));
    }
}
