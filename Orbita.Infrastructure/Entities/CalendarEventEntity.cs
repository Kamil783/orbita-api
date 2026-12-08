using Orbita.Domain.Enums;

namespace Orbita.Infrastructure.Entities;

public class CalendarEventEntity
{
    public Guid Id { get; set; }
    public Guid TeamId { get; set; }
    public Guid CreatorId { get; set; }
    public string Title { get; set; } = default!;
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public string TimeZoneId { get; set; } = default!;
    public CalendarEventVisibility Visibility { get; set; }
    public CalendarEventColor Color { get; set; }
    public string? Location { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public long Version { get; set; } = 1;
}
