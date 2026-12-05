using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Domain.Entities;

public class SavingsGoal
{
    public SavingsGoalId Id { get; private set; }
    public UserId CreatorId { get; private set; }
    public TeamId TeamId { get; private set; }
    public string Name { get; private set; }
    public long Target { get; private set; }
    public long Current { get; private set; }
    public AccountId? AccountId { get; private set; }

    private SavingsGoal() { }

    public static SavingsGoal Create(UserId creatorId, TeamId teamId, string name, long target)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        if (target <= 0)
            throw new ArgumentOutOfRangeException(nameof(target), "Target must be positive.");

        return new SavingsGoal
        {
            Id = new SavingsGoalId(Guid.NewGuid()),
            CreatorId = creatorId,
            TeamId = teamId,
            Name = name,
            Target = target,
            Current = 0
        };
    }

    public static SavingsGoal Restore(SavingsGoalId id, UserId creatorId, TeamId teamId, string name, long target, long current, AccountId? accountId = null)
    {
        return new SavingsGoal
        {
            Id = id,
            CreatorId = creatorId,
            TeamId = teamId,
            Name = name,
            Target = target,
            Current = current,
            AccountId = accountId
        };
    }

    public void LinkAccount(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (account.TeamId != TeamId || account.IsArchived || account.CurrencyCode != "RUB"
            || account.Scope == AccountScope.Personal && account.OwnerUserId != CreatorId)
            throw new ArgumentException("A savings goal requires an active RUB account owned by its creator or shared with its team.", nameof(account));
        if (AccountId is not null && AccountId != account.Id)
            throw new InvalidOperationException("The savings account cannot be replaced.");
        if (account.Balance != Current / 100m)
            throw new InvalidOperationException("The account balance must match the saved amount before linking.");
        AccountId = account.Id;
    }

    public void UpdateDetails(string? name, long? target)
    {
        if (name is not null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Name is required.", nameof(name));
            Name = name;
        }

        if (target.HasValue)
        {
            if (target.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(target), "Target must be positive.");
            if (target.Value < Current)
                throw new InvalidOperationException("Target cannot be less than current saved amount.");
            Target = target.Value;
        }
    }

    private void EnsureLegacyFunding()
    {
        if (AccountId is not null)
            throw new InvalidOperationException("Account-backed savings must be changed through transfers.");
    }

    public void AddFunds(long amount)
    {
        EnsureLegacyFunding();
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be positive.");

        Current += amount;
    }

    public void WithdrawFunds(long amount)
    {
        EnsureLegacyFunding();
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be positive.");

        if (amount > Current)
            throw new InvalidOperationException("Insufficient funds.");

        Current -= amount;
    }
}
