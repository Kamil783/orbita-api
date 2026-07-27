using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Orbita.Application.Models.Results;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Persistence;

namespace Orbita.UnitTests;

/// <summary>
/// Проверяют машину состояний UnitOfWork на реальной реляционной БД (SQLite in-memory):
/// вложенность через savepoints, идемпотентность отката и отложенные side effects.
/// </summary>
public class UnitOfWorkTests : IAsyncLifetime
{
    private SqliteConnection _connection = default!;
    private OrbitaDbContext _db = default!;
    private UnitOfWork _uow = default!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<OrbitaDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new OrbitaDbContext(options);
        await _db.Database.EnsureCreatedAsync();

        _uow = new UnitOfWork(_db, NullLogger<UnitOfWork>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _uow.DisposeAsync();
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task ExecuteAsync_CommitsOnSuccess()
    {
        var result = await _uow.ExecuteAsync(async token =>
        {
            await AddGoalAsync("saved", token);
            return Result.Ok();
        });

        result.IsSuccess.Should().BeTrue();
        (await CountGoalsAsync()).Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_RollsBackOnFailedResult()
    {
        var result = await _uow.ExecuteAsync(async token =>
        {
            await AddGoalAsync("discarded", token);
            return Result.Conflict("nope");
        });

        result.IsSuccess.Should().BeFalse();
        result.Error!.Type.Should().Be(ErrorType.Conflict);
        (await CountGoalsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_RollsBackAndRethrowsOriginalException()
    {
        var act = async () => await _uow.ExecuteAsync<Result>(async token =>
        {
            await AddGoalAsync("discarded", token);
            throw new InvalidOperationException("boom");
        });

        (await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage("boom");
        (await CountGoalsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task RollbackAsync_WithoutActiveTransaction_IsNoOp()
    {
        // Именно на это опираются catch-блоки в джобах: откат не должен бросать своё
        // исключение поверх исходного.
        var act = async () => await _uow.RollbackAsync();

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task RollbackAsync_CalledTwice_IsNoOp()
    {
        await _uow.BeginTransactionAsync();
        await AddGoalAsync("discarded");
        await _uow.RollbackAsync();

        var act = async () => await _uow.RollbackAsync();

        await act.Should().NotThrowAsync();
        (await CountGoalsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task NestedExecuteAsync_InnerFailure_KeepsOuterWork()
    {
        var result = await _uow.ExecuteAsync(async token =>
        {
            await AddGoalAsync("outer", token);

            // Внутренний уровень — savepoint: его откат не должен рушить внешнюю транзакцию.
            var inner = await _uow.ExecuteAsync(async innerToken =>
            {
                await AddGoalAsync("inner", innerToken);
                return Result.Conflict("inner failed");
            }, token);

            inner.IsSuccess.Should().BeFalse();

            return Result.Ok();
        });

        result.IsSuccess.Should().BeTrue();
        (await GoalNamesAsync()).Should().BeEquivalentTo(["outer"]);
    }

    [Fact]
    public async Task NestedExecuteAsync_OuterFailure_RollsBackInnerWork()
    {
        var result = await _uow.ExecuteAsync(async token =>
        {
            var inner = await _uow.ExecuteAsync(async innerToken =>
            {
                await AddGoalAsync("inner", innerToken);
                return Result.Ok();
            }, token);

            inner.IsSuccess.Should().BeTrue();

            return Result.Fail("outer failed");
        });

        result.IsSuccess.Should().BeFalse();
        (await CountGoalsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task AfterCommitEffects_RunOnlyAfterCommit()
    {
        var ran = false;

        await _uow.ExecuteAsync(async token =>
        {
            await _uow.EnqueueAfterCommitAsync(_ =>
            {
                ran = true;
                return Task.CompletedTask;
            }, token);

            ran.Should().BeFalse("эффект не должен выполняться до коммита");

            return Result.Ok();
        });

        ran.Should().BeTrue();
    }

    [Fact]
    public async Task AfterCommitEffects_AreDroppedOnRollback()
    {
        var ran = false;

        await _uow.ExecuteAsync(async token =>
        {
            await _uow.EnqueueAfterCommitAsync(_ =>
            {
                ran = true;
                return Task.CompletedTask;
            }, token);

            return Result.Fail("no");
        });

        ran.Should().BeFalse();
    }

    [Fact]
    public async Task AfterCommitEffect_WithoutTransaction_RunsImmediately()
    {
        var ran = false;

        await _uow.EnqueueAfterCommitAsync(_ =>
        {
            ran = true;
            return Task.CompletedTask;
        });

        ran.Should().BeTrue();
    }

    [Fact]
    public async Task DisposeAsync_RollsBackDanglingTransaction()
    {
        await _uow.BeginTransactionAsync();
        await AddGoalAsync("dangling");

        await _uow.DisposeAsync();

        _db.ChangeTracker.Clear();
        (await CountGoalsAsync()).Should().Be(0);
    }

    private async Task AddGoalAsync(string name, CancellationToken ct = default)
    {
        _db.SavingsGoals.Add(new SavingsGoalEntity
        {
            Id = Guid.NewGuid(),
            CreatorId = Guid.NewGuid(),
            TeamId = Guid.NewGuid(),
            Name = name,
            Target = 1000,
            Current = 0
        });

        await _db.SaveChangesAsync(ct);
    }

    private Task<int> CountGoalsAsync()
        => _db.SavingsGoals.AsNoTracking().CountAsync();

    private async Task<List<string>> GoalNamesAsync()
        => await _db.SavingsGoals.AsNoTracking().Select(x => x.Name).ToListAsync();
}
