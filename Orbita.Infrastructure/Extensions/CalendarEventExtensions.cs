using Orbita.Domain.Entities;
using Orbita.Domain.ValueObjects;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Extensions;

public static class CalendarEventExtensions
{
    public static CalendarEventEntity ToEntity(this CalendarEvent calendarEvent)
    {
        ArgumentNullException.ThrowIfNull(calendarEvent);
        return new CalendarEventEntity
        {
            Id = calendarEvent.Id.Id,
            TeamId = calendarEvent.TeamId.Id,
            CreatorId = calendarEvent.CreatorId.Id,
            Title = calendarEvent.Title,
            StartsAtUtc = calendarEvent.StartsAtUtc,
            EndsAtUtc = calendarEvent.EndsAtUtc,
            TimeZoneId = calendarEvent.TimeZoneId,
            Visibility = calendarEvent.Visibility,
            Color = calendarEvent.Color,
            Location = calendarEvent.Location,
            CreatedAtUtc = calendarEvent.CreatedAtUtc,
            UpdatedAtUtc = calendarEvent.UpdatedAtUtc,
            Version = calendarEvent.Version
        };
    }

    public static CalendarEvent ToDomain(this CalendarEventEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return CalendarEvent.Restore(
            id: new CalendarEventId(entity.Id),
            creatorId: new UserId(entity.CreatorId),
            teamId: new TeamId(entity.TeamId),
            title: entity.Title,
            startsAtUtc: entity.StartsAtUtc,
            endsAtUtc: entity.EndsAtUtc,
            timeZoneId: entity.TimeZoneId,
            visibility: entity.Visibility,
            color: entity.Color,
            location: entity.Location,
            createdAtUtc: entity.CreatedAtUtc,
            updatedAtUtc: entity.UpdatedAtUtc,
            version: entity.Version);
    }
}
