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
}
