using Orbita.Domain.Entities;

namespace Orbita.Application.Abstractions.Repositories;

public interface ITeamRepository
{
    Task<IReadOnlyCollection<Guid>> GetMemberIdsAsync(Guid teamId, CancellationToken ct = default);
    Task<bool> AreMembersAsync(Guid teamId, IReadOnlyCollection<Guid> userIds, CancellationToken ct = default);
    Task<Guid?> GetFinanceAccountIdAsync(Guid teamId, CancellationToken ct = default);
    Task<Team?> GetAsync(Guid teamId, CancellationToken ct = default);
    Task<List<Team>> GetAllAsync(CancellationToken ct = default);
    Task<Team> CreateAsync(Team team, CancellationToken ct = default);
    Task<Guid?> GetTeamIdByUserAsync(Guid userId, CancellationToken ct = default);
    Task SetUserTeamAsync(Guid userId, Guid teamId, CancellationToken ct = default);
}
