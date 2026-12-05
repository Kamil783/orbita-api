using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Domain.Entities;
using Orbita.Infrastructure.Entities.Mapping;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

public class WeekRepository(OrbitaDbContext db) : IWeekRepository
{
    public async Task<Week?> GetCurrentAsync(Guid teamId, CancellationToken ct = default)
    {
        var entity = await db.Weeks
            .Include(w => w.BacklogTaskWeeks)
            .Where(w => w.TeamId == teamId && !w.IsArchived)
            .OrderByDescending(w => w.CreatedAt)
            .FirstOrDefaultAsync(ct);

        return entity?.ToDomain();
    }

    public async Task<List<Week>> GetArchivedAsync(Guid teamId, CancellationToken ct = default)
    {
        var entities = await db.Weeks
            .Include(w => w.BacklogTaskWeeks)
            .Where(w => w.TeamId == teamId && w.IsArchived)
            .OrderByDescending(w => w.StartDate)
            .ToListAsync(ct);

        return entities.Select(e => e.ToDomain()).ToList();
    }

    public async Task<Week> CreateAsync(Week week, CancellationToken ct = default)
    {
        var entity = week.ToEntity();

        await db.Weeks.AddAsync(entity, ct);

        return entity.ToDomain();
    }

    public async Task<Week?> UpdateAsync(Week week, CancellationToken ct = default)
    {
        var entity = await db.Weeks
            .Include(w => w.BacklogTaskWeeks)
            .FirstOrDefaultAsync(w => w.Id == week.Id.Id, ct);

        if (entity is null)
            return null;

        entity.StartDate = week.StartDate;
        entity.EndDate = week.EndDate;
        entity.IsArchived = week.IsArchived;
        entity.HasTaskSnapshot = week.HasTaskSnapshot;

        var ids = week.TaskIds.Select(x => x.Id).ToHashSet();
        foreach (var link in entity.BacklogTaskWeeks.Where(x => !ids.Contains(x.BacklogTaskId)).ToArray())
            entity.BacklogTaskWeeks.Remove(link);
        var existing = entity.BacklogTaskWeeks.Select(x => x.BacklogTaskId).ToHashSet();
        foreach (var id in ids.Except(existing))
            entity.BacklogTaskWeeks.Add(new BacklogTaskWeekEntity { BacklogTaskId = id, WeekId = entity.Id });

        return entity.ToDomain();
    }

    public async Task ArchiveAsync(Week week, IReadOnlyCollection<BacklogTask> tasks, CancellationToken ct = default)
    {
        week.Archive();
        await UpdateAsync(week, ct);
        db.WeekTaskSnapshots.AddRange(tasks.Select(task => new WeekTaskSnapshotEntity
        {
            WeekId = week.Id.Id, BacklogTaskId = task.Id.Id, Data = WeekTaskSnapshotData.Serialize(task)
        }));
    }

    public async Task<List<BacklogTask>> GetArchivedTasksAsync(Week week, CancellationToken ct = default)
    {
        if (week.HasTaskSnapshot)
            return (await db.WeekTaskSnapshots.AsNoTracking().Where(x => x.WeekId == week.Id.Id)
                .OrderBy(x => x.BacklogTaskId).Select(x => x.Data).ToListAsync(ct))
                .Select(WeekTaskSnapshotData.Deserialize).ToList();
        // Historical states were never recorded. Return linked live data without pretending it is a snapshot.
        var ids = week.TaskIds.Select(x => x.Id).ToList();
        return (await db.BacklogTasks.AsNoTracking().Include(x => x.Assignees).Include(x => x.TimeEntries)
            .Where(x => x.TeamId == week.TeamId.Id && ids.Contains(x.Id)).OrderBy(x => x.Id).ToListAsync(ct))
            .Select(x => x.ToDomain()).ToList();
    }

    public async Task<List<Week>> GetByBacklogTaskAsync(Guid backlogTaskId, CancellationToken ct = default)
    {
        var entities = await db.Weeks
            .Include(w => w.BacklogTaskWeeks)
            .Where(w => w.BacklogTaskWeeks.Any(btw => btw.BacklogTaskId == backlogTaskId))
            .OrderBy(w => w.StartDate)
            .ToListAsync(ct);

        return entities.Select(e => e.ToDomain()).ToList();
    }
}
