using FluentAssertions;
using Orbita.Domain.Entities;
using Orbita.Domain.ValueObjects;

namespace Orbita.UnitTests;

public class RecurringTaskReminderTests
{
    [Theory]
    [InlineData(2026, 2, 28)]
    [InlineData(2028, 2, 29)]
    [InlineData(2026, 4, 30)]
    [InlineData(2026, 12, 31)]
    public void LastDay_ReceivesReminderOnClampedDueDate(int year, int month, int dueDay)
    {
        var task = Create(31);
        var dueDate = new DateTime(year, month, dueDay, 12, 0, 0, DateTimeKind.Utc);

        task.IsDueForReminderOn(dueDate.AddDays(-1)).Should().BeFalse();
        task.IsDueForReminderOn(dueDate).Should().BeTrue();
        task.IsOverdueOn(dueDate).Should().BeFalse();
    }

    [Fact]
    public void DueAndOverdue_AreDifferentMessages()
    {
        var task = Create(10);
        var dueDate = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

        task.IsDueForReminderOn(dueDate).Should().BeTrue();
        task.IsOverdueOn(dueDate).Should().BeFalse();
        task.IsDueForReminderOn(dueDate.AddDays(1)).Should().BeTrue();
        task.IsOverdueOn(dueDate.AddDays(1)).Should().BeTrue();
    }

    [Fact]
    public void Completion_InitializesCurrentCycleAndSuppressesReminder()
    {
        var task = RecurringTask.Restore(new(Guid.NewGuid()), new(Guid.NewGuid()), new(Guid.NewGuid()),
            "Аренда", null, 1, false, null, null, DateTime.UtcNow.AddMonths(-1), DateTime.UtcNow.AddMonths(-1));
        var before = DateTime.UtcNow;

        task.Update(null, null, false, null, true);

        task.IsCompleted.Should().BeTrue();
        task.LastResetAt.Should().NotBeNull();
        task.LastResetAt!.Value.Should().BeOnOrAfter(before);
        task.IsDueForReminderOn(DateTime.UtcNow).Should().BeFalse();
    }

    [Fact]
    public void NotificationDeduplication_UsesUtcCalendarDay()
    {
        var task = Create(1);
        var sent = new DateTime(2026, 12, 4, 23, 59, 0, DateTimeKind.Utc);
        task.MarkOverdueNotified(sent);

        task.WasNotifiedOn(sent.Date).Should().BeTrue();
        task.WasNotifiedOn(sent.AddMinutes(1)).Should().BeFalse();
    }

    private static RecurringTask Create(int day) => RecurringTask.Create(
        new UserId(Guid.NewGuid()), new TeamId(Guid.NewGuid()), "Аренда", null, day);
}
