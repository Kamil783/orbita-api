using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;

namespace Orbita.Application.Services;

public class TeamService(ITeamRepository teamRepository, IUnitOfWork unitOfWork) : ITeamService
{
    public async Task<Result<Team>> CreateAsync(Guid userId, string name, CancellationToken ct = default)
    {
        var existingTeamId = await teamRepository.GetTeamIdByUserAsync(userId, ct);
        if (existingTeamId is not null)
            return Result<Team>.Fail("User already belongs to a team.");

        var team = Team.Create(name);

        return await unitOfWork.ExecuteAsync(async token =>
        {
            var created = await teamRepository.CreateAsync(team, token);

            // Создатель должен попасть в команду вместе с её созданием, иначе он
            // останется без команды и не сможет её пересоздать.
            await teamRepository.SetUserTeamAsync(userId, created.Id.Id, token);

            return Result<Team>.Ok(created);
        }, ct);
    }

    public async Task<Result<List<Team>>> GetAsync(CancellationToken ct = default)
    {
        var teams = await teamRepository.GetAllAsync(ct);

        return Result<List<Team>>.Ok(teams);
    }

    public async Task<Result> AddMemberAsync(Guid teamId, Guid targetUserId, CancellationToken ct = default)
    {
        var targetTeamId = await teamRepository.GetTeamIdByUserAsync(targetUserId, ct);
        if (targetTeamId is not null)
            return Result.Fail("Target user already belongs to a team.");

        await teamRepository.SetUserTeamAsync(targetUserId, teamId, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Ok();
    }
}
