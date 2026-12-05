using FluentAssertions;
using Orbita.Domain.Entities;
using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.UnitTests;

public class RoutineTaskTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClosingOccurrence_CreatesFreshBacklogWork_RegardlessOfCompletion(bool completed)
    {
        var source = Source(completed);
        var week = new WeekId(Guid.NewGuid());
        var retainedAssignee = source.Assignees.First();

        var next = source.CreateNextRoutineOccurrence(week, [retainedAssignee]);

        next.Id.Should().NotBe(source.Id);
        next.Title.Should().Be(source.Title);
        next.Description.Should().Be(source.Description);
        next.Priority.Should().Be(source.Priority);
        next.EstimateMinutes.Should().Be(source.EstimateMinutes);
        next.CreatorId.Should().Be(source.CreatorId);
        next.TeamId.Should().Be(source.TeamId);
        next.Assignees.Should().Equal(retainedAssignee);
        next.IsRoutine.Should().BeTrue();
        next.InWeek.Should().BeFalse();
        next.IsCompleted.Should().BeFalse();
        next.IsArchived.Should().BeFalse();
        next.ProgressPct.Should().Be(0);
        next.LoggedMinutes.Should().Be(0);
        next.TimeEntries.Should().BeEmpty();
        next.DueDate.Should().BeNull();
        next.OverdueNotifiedAt.Should().BeNull();
        next.RoutineSourceTaskId.Should().Be(source.Id);
        next.RoutineSourceWeekId.Should().Be(week);

        source.InWeek.Should().BeTrue();
        source.IsCompleted.Should().Be(completed);
        source.IsArchived.Should().BeFalse();
        source.ProgressPct.Should().Be(75);
        source.LoggedMinutes.Should().Be(90);
        source.DueDate.Should().NotBeNull();
    }

    [Fact]
    public void DisabledProgress_RemainsDisabledInNextOccurrence()
    {
        var source = Source(false);
        source.SetProgressPct(null);
        source.CreateNextRoutineOccurrence(new(Guid.NewGuid()), []).ProgressPct.Should().BeNull();
    }

    [Theory]
    [InlineData("ordinary")]
    [InlineData("backlog")]
    [InlineData("archived")]
    public void WorkOutsideTheClosingRoutineCycle_CannotBeRepeated(string state)
    {
        var source = Source(false);
        if (state == "ordinary") source.SetIsRoutine(false);
        if (state == "backlog") source.SetInWeek(false);
        if (state == "archived") source.SetArchived(true);
        var repeat = () => source.CreateNextRoutineOccurrence(new(Guid.NewGuid()), []);
        repeat.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ClosingWeekIdentity_IsRequired()
    {
        var source = Source(false);
        var repeat = () => source.CreateNextRoutineOccurrence(new(Guid.Empty), []);
        repeat.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void OldCreationContract_ProducesAnOrdinaryTask()
    {
        var task = BacklogTask.Create("One-off", TodoItemPriority.Low, "", new(Guid.NewGuid()),
            new(Guid.NewGuid()), null, null, null, []);
        task.IsRoutine.Should().BeFalse();
        task.RoutineSourceTaskId.Should().BeNull();
        task.RoutineSourceWeekId.Should().BeNull();
    }

    private static BacklogTask Source(bool completed)
    {
        var id = new BacklogTaskId(Guid.NewGuid());
        var user = new UserId(Guid.NewGuid());
        return BacklogTask.Restore(id, "Weekly cleanup", TodoItemPriority.High, "Kitchen and hallway", user,
            new(Guid.NewGuid()), DateTime.UtcNow.AddDays(-7), true, completed, false, DateTime.UtcNow.AddDays(-1),
            120, 75, DateTime.UtcNow, [user, new(Guid.NewGuid())],
            [TimeEntry.Create(id, user, 90, "Actual work")], isRoutine: true);
    }
}
