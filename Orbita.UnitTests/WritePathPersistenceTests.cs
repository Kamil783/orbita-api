using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Orbita.Application.Services;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Persistence;
using Orbita.Infrastructure.Repositories;
using Orbita.Infrastructure.Services;

namespace Orbita.UnitTests;

/// <summary>
/// Репозитории больше не сохраняют сами, поэтому запись доходит до БД только если путь
/// заканчивается SaveChangesAsync/ExecuteAsync. Проверяем это сквозным сценарием и
/// читаем результат отдельным DbContext — чтобы данные брались из БД, а не из трекера.
/// </summary>
public class WritePathPersistenceTests : IAsyncLifetime
{
    private static readonly Guid UserId = Guid.NewGuid();

    private SqliteConnection _connection = default!;
    private OrbitaDbContext _db = default!;
    private UnitOfWork _uow = default!;
    private RecurringTaskService _service = default!;
    private TeamProvider _teamProvider = default!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        await _connection.OpenAsync();

        _db = CreateContext();
        await _db.Database.EnsureCreatedAsync();

        _db.Users.Add(new UserEntity { Id = UserId, UserName = "u@example.com", Email = "u@example.com" });
        await _db.SaveChangesAsync();

        _uow = new UnitOfWork(_db, NullLogger<UnitOfWork>.Instance);
        _teamProvider = new TeamProvider(new TeamRepository(_db), _uow);
        _service = new RecurringTaskService(new RecurringTaskRepository(_db), _teamProvider, _uow);
    }

    public async Task DisposeAsync()
    {
        await _uow.DisposeAsync();
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task TeamProvider_PersistsTeamOnFirstUse()
    {
        var teamId = await _teamProvider.GetTeamIdAsync(UserId);

        await using var verify = CreateContext();
        (await verify.Teams.AnyAsync(x => x.Id == teamId)).Should().BeTrue();
        (await verify.Users.FirstAsync(x => x.Id == UserId)).TeamId.Should().Be(teamId);
    }

    [Fact]
    public async Task CreateAsync_PersistsTask()
    {
        var result = await _service.CreateAsync(UserId, "Аренда", "первого числа", dayOfMonth: 1);

        result.IsSuccess.Should().BeTrue();

        await using var verify = CreateContext();
        var stored = await verify.RecurringTasks.SingleAsync();
        stored.Title.Should().Be("Аренда");
        stored.DayOfMonth.Should().Be(1);
    }

    [Fact]
    public async Task UpdateAsync_PersistsChanges()
    {
        var created = await _service.CreateAsync(UserId, "Аренда", null, dayOfMonth: 1);
        var taskId = created.Value!.Id.Id;

        var result = await _service.UpdateAsync(
            UserId, taskId,
            title: "Аренда квартиры",
            description: null,
            clearDescription: false,
            dayOfMonth: 5,
            isCompleted: true);

        result.IsSuccess.Should().BeTrue();

        await using var verify = CreateContext();
        var stored = await verify.RecurringTasks.SingleAsync(x => x.Id == taskId);
        stored.Title.Should().Be("Аренда квартиры");
        stored.DayOfMonth.Should().Be(5);
        stored.IsCompleted.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteAsync_PersistsRemoval()
    {
        var created = await _service.CreateAsync(UserId, "Аренда", null, dayOfMonth: 1);
        var taskId = created.Value!.Id.Id;

        var result = await _service.DeleteAsync(UserId, taskId);

        result.IsSuccess.Should().BeTrue();

        await using var verify = CreateContext();
        (await verify.RecurringTasks.AnyAsync(x => x.Id == taskId)).Should().BeFalse();
    }

    private OrbitaDbContext CreateContext()
        => new(new DbContextOptionsBuilder<OrbitaDbContext>().UseSqlite(_connection).Options);
}
