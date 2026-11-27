using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Orbita.Infrastructure.Persistence;

/// <summary>
/// Транзакция для многошаговых методов репозитория. Если вызывающий код уже открыл
/// транзакцию через <see cref="UnitOfWork"/> — присоединяемся к ней и ничего не делаем,
/// границами управляет внешний уровень.
/// </summary>
public readonly struct LocalTransaction(IDbContextTransaction? transaction) : IAsyncDisposable
{
    public async Task CommitAsync(CancellationToken ct = default)
    {
        if (transaction is not null)
            await transaction.CommitAsync(ct);
    }

    /// <summary>Незакоммиченная транзакция откатывается при Dispose.</summary>
    public async ValueTask DisposeAsync()
    {
        if (transaction is not null)
            await transaction.DisposeAsync();
    }
}

public static class OrbitaDbContextExtensions
{
    public static async Task<LocalTransaction> BeginLocalTransactionAsync(
        this OrbitaDbContext db, CancellationToken ct = default)
        => new(db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(ct)
            : null);

    /// <summary>
    /// Готовит контекст к set-based запросу (ExecuteUpdate/ExecuteDelete). Такие запросы
    /// выполняются немедленно и в обход трекера, поэтому накопленные изменения нужно
    /// отправить до них — иначе они уедут в чужой SaveChanges уже после этого SQL.
    /// </summary>
    public static async Task FlushBeforeSetBasedAsync(this OrbitaDbContext db, CancellationToken ct = default)
    {
        if (db.ChangeTracker.HasChanges())
            await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Отцепляет сущности, которых коснулся set-based запрос: их значения в трекере
    /// после него недостоверны. В отличие от ChangeTracker.Clear() не выбрасывает
    /// несохранённые изменения вызывающего кода.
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
