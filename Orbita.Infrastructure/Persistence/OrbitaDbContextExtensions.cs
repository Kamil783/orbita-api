using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Orbita.Infrastructure.Persistence;

public static class OrbitaDbContextExtensions
{
    public static async Task<LocalTransaction> BeginLocalTransactionAsync(this OrbitaDbContext db, CancellationToken ct = default)
        => new(db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(ct)
            : null);

    /// <summary>
    /// Сохраняет накопленные изменения перед немедленным ExecuteUpdate или ExecuteDelete.
    /// </summary>
    public static async Task FlushBeforeSetBasedAsync(this OrbitaDbContext db, CancellationToken ct = default)
    {
        if (db.ChangeTracker.HasChanges())
            await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Отсоединяет затронутые массовым запросом сущности, сохраняя остальные изменения в трекере.
    /// </summary>
    public static void DetachTracked<TEntity>(this OrbitaDbContext db, Func<TEntity, bool> affected)
        where TEntity : class
    {
        var entries = db.ChangeTracker.Entries<TEntity>()
            .Where(e => affected(e.Entity))
            .ToList();

        foreach (var entry in entries)
            entry.State = EntityState.Detached;
    }
}
