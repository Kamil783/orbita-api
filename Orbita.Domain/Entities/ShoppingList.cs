using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Domain.Entities;

public class ShoppingList
{
    public ShoppingListId Id { get; private set; }
    public UserId CreatorId { get; private set; }
    public TeamId TeamId { get; private set; }
    public string Name { get; private set; }
    public bool IsFromBalance { get; private set; }
    public bool UsesAccountLedger { get; private set; }
    /// <summary>Planned source for new purchases; existing payments retain their own source.</summary>
    public AccountId? AccountId { get; private set; }
    public bool Pinned { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public List<ShoppingListItem> Items { get; private set; } = new();

    private ShoppingList() { }

    public static ShoppingList Create(UserId creatorId, TeamId teamId, string name, bool isFromBalance)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        return new ShoppingList
        {
            Id = new ShoppingListId(Guid.NewGuid()),
            CreatorId = creatorId,
            TeamId = teamId,
            Name = name,
            IsFromBalance = isFromBalance,
            Pinned = false,
            CreatedAt = DateTime.UtcNow,
            Items = new List<ShoppingListItem>()
        };
    }

    public void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));
        Name = name;
    }

    public void SetPinned(bool pinned) => Pinned = pinned;

    public void SetIsFromBalance(bool isFromBalance)
    {
        if (UsesAccountLedger && isFromBalance != (AccountId is not null))
            throw new InvalidOperationException("The payment source of a migrated shopping list cannot be changed.");
        IsFromBalance = isFromBalance;
    }

    public void EnableAccountLedger(Account? account)
    {
        if (account is not null && (account.TeamId != TeamId || account.Scope != AccountScope.Shared
            || account.OwnerUserId is not null || account.CurrencyCode != "RUB"))
            throw new ArgumentException("Shopping lists require a shared RUB account of their team.", nameof(account));
        if (UsesAccountLedger)
        {
            if (AccountId != account?.Id)
                throw new InvalidOperationException("The payment source cannot be changed.");
            return;
        }
        if (Items.Any(i => i.FinanceTransactionId is not null || i.AccountTransactionId is not null))
            throw new InvalidOperationException("Existing payment links must be migrated together with the list.");
        UsesAccountLedger = true;
        AccountId = account?.Id;
        IsFromBalance = account is not null;
    }

    public static ShoppingList Restore(
        ShoppingListId id,
        UserId creatorId,
        TeamId teamId,
        string name,
        bool isFromBalance,
        bool pinned,
        DateTime createdAt,
        List<ShoppingListItem> items, bool usesAccountLedger = false, AccountId? accountId = null)
    {
        if (!usesAccountLedger && accountId is not null
            || usesAccountLedger && isFromBalance != (accountId is not null))
            throw new ArgumentException("The shopping list source does not match its ledger.");
        if (usesAccountLedger ? items.Any(i => i.FinanceTransactionId is not null)
            : items.Any(i => i.AccountTransactionId is not null))
            throw new ArgumentException("Item payment links must use the shopping list's ledger.");
        return new ShoppingList
        {
            Id = id,
            CreatorId = creatorId,
            TeamId = teamId,
            Name = name,
            IsFromBalance = isFromBalance,
            Pinned = pinned,
            CreatedAt = createdAt,
            Items = items,
            UsesAccountLedger = usesAccountLedger,
            AccountId = accountId
        };
    }
}
