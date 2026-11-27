using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Domain.Entities;

namespace Orbita.Infrastructure.Services;

public class TeamProvider(ITeamRepository teamRepository, IUnitOfWork unitOfWork) : ITeamProvider
{
    public async Task<Guid> GetTeamIdAsync(Guid userId, CancellationToken ct = default)
    {
        var teamId = await teamRepository.GetTeamIdByUserAsync(userId, ct);

        if (teamId is not null)
            return teamId.Value;

        var team = Team.Create($"Personal");
        await teamRepository.CreateAsync(team, ct);
        await teamRepository.SetUserTeamAsync(userId, team.Id.Id, ct);

        // Сохраняем сразу: метод вызывается первым шагом почти каждого сценария, в том числе
        // читающего, и возвращённый TeamId уже используется как существующий.
        await unitOfWork.SaveChangesAsync(ct);

        return team.Id.Id;
    }
}
