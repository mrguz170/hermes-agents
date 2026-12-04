using CoreBridge.Application.Booking;

namespace CoreBridge.Tests;

public sealed class FakeCalendarEventWriter : ICalendarEventWriter
{
    private readonly Dictionary<string, CalendarEventInfo> _events = new();

    public int CallCount { get; private set; }
    public CalendarEventInput? LastInput { get; private set; }
    public int DeleteCount { get; private set; }
    public string? LastDeletedEventId { get; private set; }
    public int UpdateCount { get; private set; }
    public CalendarUpdateInput? LastUpdateInput { get; private set; }

    public void Reset()
    {
        CallCount = 0;
        LastInput = null;
        DeleteCount = 0;
        LastDeletedEventId = null;
        UpdateCount = 0;
        LastUpdateInput = null;
        _events.Clear();
    }

    public Task<CalendarEventResult> CreateEventAsync(CalendarEventInput input, CancellationToken cancellationToken)
    {
        CallCount++;
        LastInput = input;
        var id = $"fake-event-{CallCount}";
        _events[id] = new CalendarEventInfo(id, input.Summary, input.Location, input.Description, input.StartAt, input.EndAt,
            $"https://calendar.example.test/{id}", "confirmed");
        return Task.FromResult(new CalendarEventResult(id, $"https://calendar.example.test/{id}"));
    }

    public void SeedEvent(CalendarEventInfo eventInfo) => _events[eventInfo.EventId] = eventInfo;

    public Task<IReadOnlyList<CalendarEventInfo>> ListEventsAsync(CalendarListInput input, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CalendarEventInfo>>(_events.Values
            .Where(x => x.EndAt > input.TimeMin && x.StartAt < input.TimeMax)
            .OrderBy(x => x.StartAt)
            .Take(Math.Clamp(input.MaxResults, 1, 100))
            .ToList());

    public Task<CalendarEventResult> UpdateEventAsync(CalendarUpdateInput input, CancellationToken cancellationToken)
    {
        UpdateCount++;
        LastUpdateInput = input;
        if (!_events.TryGetValue(input.EventId, out var existing))
            throw new ArgumentException($"No existe el evento '{input.EventId}'.");
        _events[input.EventId] = existing with
        {
            Summary = input.Summary ?? existing.Summary,
            Location = input.Location ?? existing.Location,
            Description = input.Description ?? existing.Description,
            StartAt = input.StartAt ?? existing.StartAt,
            EndAt = input.EndAt ?? existing.EndAt
        };
        return Task.FromResult(new CalendarEventResult(input.EventId, existing.HtmlLink));
    }

    public Task DeleteEventAsync(CalendarDeleteInput input, CancellationToken cancellationToken)
    {
        DeleteCount++;
        LastDeletedEventId = input.EventId;
        if (!_events.Remove(input.EventId))
            throw new ArgumentException($"No existe el evento '{input.EventId}'.");
        return Task.CompletedTask;
    }
}
