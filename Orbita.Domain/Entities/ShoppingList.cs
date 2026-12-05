using Orbita.Domain.ValueObjects;

namespace Orbita.Domain.Entities;

public class ShoppingList
{
    public ShoppingListId Id { get; private set; }
    public UserId CreatorId { get; private set; }
    public TeamId TeamId { get; private set; }
    public string Name { get; private set; }
    /// <summary>Planned source for future purchases. Existing payments retain their actual source.</summary>
    public AccountId? AccountId { get; private set; }
    public bool Pinned { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public List<ShoppingListItem> Items { get; private set; } = [];

    private ShoppingList() { }

    public static ShoppingList Create(UserId creatorId, TeamId teamId, string name, Account? account)
    {
        var list = new ShoppingList
        {
            Id = new ShoppingListId(Guid.NewGuid()), CreatorId = creatorId, TeamId = teamId,
            CreatedAt = DateTime.UtcNow,
        };
        list.SetName(name);
        list.SetAccount(account);
        return list;
    }

    public void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));
        if (name.Trim().Length > 200)
            throw new ArgumentException("Name must not exceed 200 characters.", nameof(name));
        Name = name.Trim();
    }

    public void SetPinned(bool pinned) => Pinned = pinned;

    public void SetAccount(Account? account)
    {
        if (account is not null && (account.TeamId != TeamId || account.IsArchived || account.CurrencyCode != "RUB"))
            throw new ArgumentException("Shopping lists require an active RUB account of their team.", nameof(account));
        AccountId = account?.Id;
    }

    public static ShoppingList Restore(ShoppingListId id, UserId creatorId, TeamId teamId, string name,
        bool pinned, DateTime createdAt, List<ShoppingListItem> items, AccountId? accountId = null) => new()
    {
        Id = id, CreatorId = creatorId, TeamId = teamId, Name = name, Pinned = pinned,
        CreatedAt = createdAt, Items = items, AccountId = accountId,
    };
}
