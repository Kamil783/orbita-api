using Orbita.Application.Models.Results;

namespace Orbita.Application.Abstractions;

/// <summary>
/// Граница изменения данных. Репозитории только накапливают изменения — записью
/// управляет вызывающий код: <see cref="SaveChangesAsync"/> для одного агрегата,
/// <see cref="ExecuteAsync{T}"/> когда нужна транзакция на несколько агрегатов.
/// Вложенные уровни поддерживаются: внутренний открывает savepoint, поэтому его
/// откат не рушит внешнюю транзакцию.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Сбрасывает накопленные репозиториями изменения одним пакетом. Без активной
    /// транзакции SaveChanges сам по себе атомарен, поэтому для правки одного агрегата
    /// транзакция не нужна.
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>
    /// Открывает транзакцию — или savepoint, если транзакция уже открыта на этом scope.
    /// </summary>
    Task BeginTransactionAsync(CancellationToken ct = default);

    /// <summary>
    /// Фиксирует текущий уровень. Реальный COMMIT происходит только на внешнем уровне,
    /// после чего выполняются эффекты, отложенные через <see cref="EnqueueAfterCommitAsync"/>.
    /// </summary>
    Task CommitAsync(CancellationToken ct = default);

    /// <summary>
    /// Откатывает текущий уровень. Идемпотентен: вызов без активной транзакции — no-op,
    /// поэтому безопасен в catch-блоках и не маскирует исходное исключение.
    /// </summary>
    Task RollbackAsync(CancellationToken ct = default);

    /// <summary>
    /// Выполняет <paramref name="action"/> в транзакции: при успешном <see cref="Result"/>
    /// сохраняет накопленные изменения и коммитит, при неуспешном или при исключении — откатывает.
    /// Вызывать <see cref="SaveChangesAsync"/> внутри не нужно.
    /// </summary>
    Task<Result<T>> ExecuteAsync<T>(Func<CancellationToken, Task<Result<T>>> action, CancellationToken ct = default);

    /// <inheritdoc cref="ExecuteAsync{T}"/>
    Task<Result> ExecuteAsync(Func<CancellationToken, Task<Result>> action, CancellationToken ct = default);

    /// <summary>
    /// Регистрирует внешний side effect (SignalR-пуш, письмо, вебхук), который должен
    /// произойти только если транзакция реально закоммитилась. При откате эффект отбрасывается.
    /// Без активной транзакции выполняется немедленно.
    /// </summary>
    Task EnqueueAfterCommitAsync(Func<CancellationToken, Task> effect, CancellationToken ct = default);
}
