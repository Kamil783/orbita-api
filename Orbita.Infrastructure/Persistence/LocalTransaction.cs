using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Orbita.Infrastructure.Persistence;

/// <summary>
/// Локальная транзакция репозитория. При наличии внешней транзакции границами управляет вызывающий код.
/// </summary>
public readonly struct LocalTransaction(IDbContextTransaction? transaction) : IAsyncDisposable
{
    public async Task CommitAsync(CancellationToken ct = default)
    {
        if (transaction is not null)
            await transaction.CommitAsync(ct);
    }

    /// <summary>
    /// Незакоммиченная транзакция откатывается при Dispose.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (transaction is not null)
            await transaction.DisposeAsync();
    }
}
