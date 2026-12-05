using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Domain.Entities;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Services;

public sealed class TeamProvider(OrbitaDbContext db) : ITeamProvider
{
    public async Task<Guid> GetTeamIdAsync(Guid userId, CancellationToken ct = default)
    {
        var existing = await db.Users.AsNoTracking().Where(x => x.Id == userId).Select(x => x.TeamId).SingleAsync(ct);
        if (existing.HasValue) return existing.Value;
        await using var tx = await db.BeginLocalTransactionAsync(ct);
        await db.FlushBeforeSetBasedAsync(ct);
        // PostgreSQL locks the member row; SQLite test transactions serialize writes at database level.
        var users = db.Database.IsNpgsql()
            ? db.Users.FromSqlInterpolated($"SELECT * FROM \"AspNetUsers\" WHERE \"Id\" = {userId} FOR NO KEY UPDATE")
            : db.Users;
        var user = await users.AsNoTracking().SingleAsync(x => x.Id == userId, ct);
        if (user.TeamId.HasValue)
        {
            await tx.CommitAsync(ct);
            return user.TeamId.Value;
        }
        var team = Team.Create("Personal");
        db.Teams.Add(new TeamEntity { Id = team.Id.Id, Name = team.Name, CreatedAt = team.CreatedAt, UpdatedAt = team.UpdatedAt });
        await db.SaveChangesAsync(ct);
        await db.Users.Where(x => x.Id == userId).ExecuteUpdateAsync(s => s.SetProperty(x => x.TeamId, team.Id.Id), ct);
        db.DetachTracked<UserEntity>(x => x.Id == userId);
        await tx.CommitAsync(ct);
        return team.Id.Id;
    }
}
