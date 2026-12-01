using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Domain.Entities;

public class Team
{
    public TeamId Id { get; private set; }
    public string Name { get; private set; }
    public AccountId? FinanceAccountId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private readonly List<UserProfile> _teamMembers = [];
    public IReadOnlyCollection<UserProfile> TeamMembers => _teamMembers.AsReadOnly();

    private Team() { }

    public static Team Create(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        return new Team
        {
            Id = new TeamId(Guid.NewGuid()),
            Name = name,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    /// <summary>Binds the dedicated account once; ordinary shared accounts remain independent.</summary>
    public void LinkFinanceAccount(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (account.TeamId != Id || account.Scope != AccountScope.Shared
            || account.OwnerUserId is not null || account.CurrencyCode != "RUB")
            throw new ArgumentException("The finance account must be a shared RUB account of this team.", nameof(account));
        if (FinanceAccountId is not null && FinanceAccountId != account.Id)
            throw new InvalidOperationException("The team's finance account cannot be replaced.");
        if (FinanceAccountId == account.Id)
            return;
        FinanceAccountId = account.Id;
        UpdatedAt = DateTime.UtcNow;
    }

    public static Team Restore(Guid id, string name, DateTime createdAt, DateTime updatedAt, IEnumerable<UserProfile> teamMembers, AccountId? financeAccountId = null)
    {
        var team = new Team
        {
            Id = new TeamId(id),
            Name = name,
            FinanceAccountId = financeAccountId,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt
        };
        team._teamMembers.AddRange(teamMembers);
        return team;
    }
}
