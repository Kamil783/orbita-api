using Orbita.Application.Models.Results;

namespace Orbita.Application.Abstractions;

/// <summary>
/// Управляет сохранением и транзакциями. Вложенные операции используют savepoint.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Сохраняет накопленные изменения. Без явной транзакции сохранение атомарно.
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>
    /// Открывает транзакцию - или savepoint, если транзакция уже открыта на этом scope.
    /// </summary>
    Task BeginTransactionAsync(CancellationToken ct = default);

    /// <summary>
    /// Фиксирует текущий уровень. Реальный COMMIT происходит только на внешнем уровне,
    /// после чего выполняются эффекты, отложенные через <see cref="EnqueueAfterCommitAsync"/>.
    /// </summary>
    Task CommitAsync(CancellationToken ct = default);

    /// <summary>
    /// Откатывает текущий уровень. Идемпотентен: вызов без активной транзакции - no-op,
    /// поэтому безопасен в catch-блоках и не маскирует исходное исключение.
    /// </summary>
    Task RollbackAsync(CancellationToken ct = default);

    /// <summary>
    /// Выполняет <paramref name="action"/> в транзакции: при успехе сохраняет и фиксирует изменения,
    /// при ошибке или исключении откатывает. Дополнительный SaveChangesAsync не нужен.
    /// </summary>
    Task<Result<T>> ExecuteAsync<T>(Func<CancellationToken, Task<Result<T>>> action, CancellationToken ct = default);

    /// <inheritdoc cref="ExecuteAsync{T}"/>
    Task<Result> ExecuteAsync(Func<CancellationToken, Task<Result>> action, CancellationToken ct = default);

    /// <summary>
    /// Откладывает внешний эффект до коммита; при откате удаляет его.
    /// Без активной транзакции выполняет немедленно.
    /// </summary>
    Task EnqueueAfterCommitAsync(Func<CancellationToken, Task> effect, CancellationToken ct = default);
}
