using Orbita.Domain.Entities;
using Orbita.Domain.ValueObjects;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Extensions;

public static class SavingsGoalExtensions
{
    public static SavingsGoalEntity ToEntity(this SavingsGoal goal)
    {
        return new SavingsGoalEntity
        {
            Id = goal.Id.Id,
            CreatorId = goal.CreatorId.Id,
            TeamId = goal.TeamId.Id,
            Name = goal.Name,
            Target = goal.Target,
            Current = goal.Current,
            AccountId = goal.AccountId?.Id
        };
    }

    private static long GetAccountCurrent(SavingsGoalEntity entity)
    {
        var account = entity.Account ?? throw new InvalidOperationException("The savings account must be loaded.");
        if (account.TeamId != entity.TeamId || account.CurrencyCode != "RUB"
            || account.Scope == Orbita.Domain.Enums.AccountScope.Shared && account.OwnerUserId is not null
            || account.Scope == Orbita.Domain.Enums.AccountScope.Personal && account.OwnerUserId != entity.CreatorId
            || account.Balance < 0 || decimal.Round(account.Balance, 2) != account.Balance)
            throw new InvalidOperationException("Invalid savings account state.");
        return checked((long)(account.Balance * 100m));
    }

    public static SavingsGoal ToDomain(this SavingsGoalEntity entity)
    {
        return SavingsGoal.Restore(
            id: new SavingsGoalId(entity.Id),
            creatorId: new UserId(entity.CreatorId),
            teamId: new TeamId(entity.TeamId),
            name: entity.Name,
            target: entity.Target,
            current: entity.AccountId.HasValue ? GetAccountCurrent(entity) : entity.Current,
            accountId: entity.AccountId.HasValue ? new AccountId(entity.AccountId.Value) : null
        );
    }
}
