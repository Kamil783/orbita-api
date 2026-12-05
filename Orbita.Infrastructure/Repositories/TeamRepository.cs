using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Domain.Entities;
using Orbita.Domain.ValueObjects;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

public class TeamRepository(OrbitaDbContext db) : ITeamRepository
{
    public async Task<IReadOnlyCollection<Guid>> GetMemberIdsAsync(Guid teamId, CancellationToken ct = default)
        => await db.Users.AsNoTracking().Where(x => x.TeamId == teamId).Select(x => x.Id).ToListAsync(ct);

    public async Task<bool> AreMembersAsync(Guid teamId, IReadOnlyCollection<Guid> userIds, CancellationToken ct = default)
    {
        var distinct = userIds.Distinct().ToArray();
        return await db.Users.CountAsync(x => x.TeamId == teamId && distinct.Contains(x.Id), ct) == distinct.Length;
    }

    public Task<Guid?> GetFinanceAccountIdAsync(Guid teamId, CancellationToken ct = default)
        => db.Teams.Where(x => x.Id == teamId).Select(x => x.FinanceAccountId).FirstOrDefaultAsync(ct);

    public async Task<Team?> GetAsync(Guid teamId, CancellationToken ct = default)
    {
        var entity = await db.Teams
            .Include(t => t.TeamMembers)
            .ThenInclude(tm => tm.UserProfile)
            .FirstOrDefaultAsync(t => t.Id == teamId, ct);

        if (entity is null)
            return null;

        var members = entity.TeamMembers.Select(m => new UserProfile
        {
            UserId = new UserId(m.Id),
            Name = m.UserProfile!.Name,
            AvatarData = m.UserProfile.AvatarData,
        });

        return Team.Restore(entity.Id, entity.Name, entity.CreatedAt, entity.UpdatedAt ?? entity.CreatedAt, members,
            entity.FinanceAccountId.HasValue ? new AccountId(entity.FinanceAccountId.Value) : null);
    }

    public async Task<Team> CreateAsync(Team team, CancellationToken ct = default)
    {
        var entity = new TeamEntity
        {
            Id = team.Id.Id,
            Name = team.Name,
            FinanceAccountId = team.FinanceAccountId?.Id,
            CreatedAt = team.CreatedAt,
            UpdatedAt = team.UpdatedAt
        };

        await db.Teams.AddAsync(entity, ct);

        return team;
    }

    public async Task<Guid?> GetTeamIdByUserAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        return user?.TeamId;
    }

    public async Task SetUserTeamAsync(Guid userId, Guid teamId, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is not null)
        {
            user.TeamId = teamId;
        }
    }

    public async Task<List<Team>> GetAllAsync(CancellationToken ct = default)
    {
        var teams = await db.Teams
            .Include(t => t.TeamMembers)
            .ThenInclude(u => u.UserProfile)
            .ToListAsync(ct);

        var result = teams.Select(entity =>
        {
            var members = entity.TeamMembers.Select(m => new UserProfile
            {
                UserId = new UserId(m.Id),
                Name = m.UserProfile!.Name,
                AvatarData = m.UserProfile.AvatarData,
            });
            return Team.Restore(entity.Id, entity.Name, entity.CreatedAt, entity.UpdatedAt ?? entity.CreatedAt, members,
                entity.FinanceAccountId.HasValue ? new AccountId(entity.FinanceAccountId.Value) : null);
        }).ToList();

        return result;
    }
}
