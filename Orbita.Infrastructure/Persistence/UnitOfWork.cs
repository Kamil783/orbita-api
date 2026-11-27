using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Orbita.Application.Abstractions;
using Orbita.Application.Models.Results;

namespace Orbita.Infrastructure.Persistence;

public sealed class UnitOfWork(OrbitaDbContext db, ILogger<UnitOfWork> logger) : IUnitOfWork, IAsyncDisposable
{
    /// <param name="Savepoint">
    /// null - внешний уровень (реальная транзакция), иначе имя savepoint.
    /// </param>
    /// <param name="EffectsAtEntry">
    /// Сколько отложенных эффектов было зарегистрировано на входе в уровень.
    /// </param>
    private readonly record struct Scope(string? Savepoint, int EffectsAtEntry);

    private readonly Stack<Scope> _scopes = new();
    private readonly List<Func<CancellationToken, Task>> _afterCommit = [];

    private IDbContextTransaction? _transaction;
    private int _savepointCounter;

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);

    public async Task BeginTransactionAsync(CancellationToken ct = default)
    {
        if (_transaction is null)
        {
            _transaction = await db.Database.BeginTransactionAsync(ct);
            _scopes.Push(new Scope(null, _afterCommit.Count));
            return;
        }

        // Изменения, накопленные внешним уровнем, отправляем до создания точки возврата:
        // иначе откат вложенного уровня (он сбрасывает трекер) выбросил бы и их.
        await db.FlushBeforeSetBasedAsync(ct);

        var savepoint = $"uow_{++_savepointCounter}";
        await _transaction.CreateSavepointAsync(savepoint, ct);
        _scopes.Push(new Scope(savepoint, _afterCommit.Count));
    }

    public async Task CommitAsync(CancellationToken ct = default)
    {
        if (_scopes.Count == 0)
            throw new InvalidOperationException("No active transaction to commit.");

        var scope = _scopes.Peek();

        if (scope.Savepoint is not null)
        {
            // Вложенный уровень: снимаем точку возврата, реальный COMMIT сделает внешний уровень.
            await _transaction!.ReleaseSavepointAsync(scope.Savepoint, ct);
            _scopes.Pop();
            return;
        }

        await _transaction!.CommitAsync(ct);
        _scopes.Pop();
        await DisposeTransactionAsync();

        await RunAfterCommitEffectsAsync(ct);
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        // Идемпотентность: откат без активной транзакции — не ошибка. Так catch-блоки
        // и повторные откаты не подменяют исходное исключение своим.
        if (_scopes.Count == 0)
            return;

        var scope = _scopes.Peek();

        // Откат — компенсирующее действие: отменённый ct не должен его сорвать.
        if (scope.Savepoint is not null)
            await _transaction!.RollbackToSavepointAsync(scope.Savepoint, CancellationToken.None);
        else
            await _transaction!.RollbackAsync(CancellationToken.None);

        _scopes.Pop();
        _afterCommit.RemoveRange(scope.EffectsAtEntry, _afterCommit.Count - scope.EffectsAtEntry);

        if (scope.Savepoint is null)
            await DisposeTransactionAsync();

        // Сбрасываем трекер: несохранённые изменения этого уровня больше не нужны, а уже
        // отправленные после ROLLBACK не соответствуют БД. Изменения внешнего уровня при
        // откате к savepoint не теряются — они отправлены до его создания.
        db.ChangeTracker.Clear();
    }

    public Task<Result<T>> ExecuteAsync<T>(Func<CancellationToken, Task<Result<T>>> action, CancellationToken ct = default)
        => RunInTransactionAsync(action, ct);

    public Task<Result> ExecuteAsync(Func<CancellationToken, Task<Result>> action, CancellationToken ct = default)
        => RunInTransactionAsync(action, ct);

    public async Task EnqueueAfterCommitAsync(Func<CancellationToken, Task> effect, CancellationToken ct = default)
    {
        if (_scopes.Count == 0)
        {
            await effect(ct);
            return;
        }

        _afterCommit.Add(effect);
    }

    public async ValueTask DisposeAsync()
    {
        // Диагностика забытого сохранения: репозитории сами не пишут, поэтому
        // неотправленные изменения на этом моменте — потерянная запись.
        if (db.ChangeTracker.HasChanges())
        {
            var pending = db.ChangeTracker.Entries()
                .Count(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted);

            logger.LogError(
                "UnitOfWork disposed with {Count} unsaved change(s); they are discarded. " +
                "The write path is missing a SaveChangesAsync/ExecuteAsync call.",
                pending);
        }

        if (_transaction is null)
            return;

        // Сюда попадаем, только если кто-то открыл транзакцию и не закрыл её.
        logger.LogWarning("UnitOfWork disposed with an open transaction; rolling back.");

        try
        {
            await _transaction.RollbackAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Rollback on dispose failed.");
        }
        finally
        {
            _scopes.Clear();
            _afterCommit.Clear();
            await DisposeTransactionAsync();
        }
    }

    private async Task<TResult> RunInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> action, CancellationToken ct)
        where TResult : Result
    {
        // Внешний уровень оборачиваем в execution strategy — это единственный способ
        // не сломать ручные транзакции, если для Npgsql включат EnableRetryOnFailure.
        // Вложенные уровни уже внутри стратегии внешнего.
        if (_transaction is not null)
            return await CoreAsync();

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(CoreAsync);

        async Task<TResult> CoreAsync()
        {
            await BeginTransactionAsync(ct);

            try
            {
                var result = await action(ct);

                if (result.IsSuccess)
                {
                    await SaveChangesAsync(ct);
                    await CommitAsync(ct);
                }
                else
                {
                    await RollbackAsync(ct);
                }

                return result;
            }
            catch
            {
                await SafeRollbackAsync();
                throw;
            }
        }
    }

    /// <summary>
    /// Откат, который не подменяет исходное исключение своим.
    /// </summary>
    private async Task SafeRollbackAsync()
    {
        try
        {
            await RollbackAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Rollback failed; original exception is rethrown.");
        }
    }

    /// <summary>
    /// Эффекты выполняются уже после COMMIT: их падение не должно откатывать
    /// зафиксированные данные, поэтому ошибки только логируются.
    /// </summary>
    private async Task RunAfterCommitEffectsAsync(CancellationToken ct)
    {
        if (_afterCommit.Count == 0)
            return;

        var effects = _afterCommit.ToArray();
        _afterCommit.Clear();

        foreach (var effect in effects)
        {
            try
            {
                await effect(ct);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "After-commit effect failed.");
            }
        }
    }

    private async Task DisposeTransactionAsync()
    {
        if (_transaction is null)
            return;

        await _transaction.DisposeAsync();
        _transaction = null;
        _savepointCounter = 0;
    }
}
