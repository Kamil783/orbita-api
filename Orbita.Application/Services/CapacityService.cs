using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;
using Orbita.Domain.ValueObjects;

namespace Orbita.Application.Services;

public class CapacityService(
    ITeamCapacityRepository teamCapacityRepository,
    ITeamProvider teamProvider,
    IUnitOfWork unitOfWork) : ICapacityService
{
    public async Task<Result<TeamCapacity>> GetAsync(Guid userId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var capacity = await teamCapacityRepository.GetAsync(teamId, ct);
        if (capacity is null)
        {
            capacity = TeamCapacity.Create(new TeamId(teamId));
            capacity = await teamCapacityRepository.CreateAsync(capacity, ct);
            await unitOfWork.SaveChangesAsync(ct);
        }

        return Result<TeamCapacity>.Ok(capacity);
    }

    public async Task<Result<TeamCapacity>> UpdateAsync(
        Guid userId, int weekdayHours, int weekendHours, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        // UpdateAsync сам создаёт строку, если её нет — отдельный CreateAsync здесь дал бы
        // вторую Added-сущность с тем же ключом.
        var capacity = await teamCapacityRepository.GetAsync(teamId, ct)
                       ?? TeamCapacity.Create(new TeamId(teamId));

        capacity.Update(weekdayHours, weekendHours);
        var updated = await teamCapacityRepository.UpdateAsync(capacity, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result<TeamCapacity>.Ok(updated);
    }
}
