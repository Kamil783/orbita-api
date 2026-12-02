using Orbita.Domain.ValueObjects;

namespace Orbita.Domain.Entities;

public class ShoppingListItem
{
    public ShoppingListItemId Id { get; private set; }
    public ShoppingListId ListId { get; private set; }
    public FinanceTransactionId? FinanceTransactionId { get; private set; }
    public AccountTransactionId? AccountTransactionId { get; private set; }
    public string Name { get; private set; }
    public long? Price { get; private set; }
    public bool Bought { get; private set; }
    public int Order { get; private set; }

    private ShoppingListItem() { }

    public static ShoppingListItem Create(ShoppingListId listId, string name, long? price, int order)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        if (price is < 0)
            throw new ArgumentOutOfRangeException(nameof(price), "Price must be non-negative.");

        return new ShoppingListItem
        {
            Id = new ShoppingListItemId(Guid.NewGuid()),
            ListId = listId,
            FinanceTransactionId = null,
            Name = name,
            Price = price,
            Bought = false,
            Order = order
        };
    }

    public static ShoppingListItem Restore(
        ShoppingListItemId id,
        ShoppingListId listId,
        FinanceTransactionId? financeTransactionId,
        string name,
        long? price,
        bool bought,
        int order, AccountTransactionId? accountTransactionId = null)
    {
        if (financeTransactionId is not null && accountTransactionId is not null)
            throw new ArgumentException("A shopping item cannot reference two payment ledgers.");
        return new ShoppingListItem
        {
            Id = id,
            ListId = listId,
            FinanceTransactionId = financeTransactionId,
            AccountTransactionId = accountTransactionId,
            Name = name,
            Price = price,
            Bought = bought,
            Order = order
        };
    }

    public void UpdateDetails(string? name, long? price)
    {
        if (name is not null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Name is required.", nameof(name));
            Name = name;
        }

        if (price is not null)
        {
            if (price < 0)
                throw new ArgumentOutOfRangeException(nameof(price), "Price must be non-negative.");

            Price = price;
        }
    }

    public void SetOrder(int order) => Order = order;

    public void LinkFinanceTransaction(FinanceTransactionId transactionId)
    {
        if (AccountTransactionId is not null)
            throw new InvalidOperationException("The item already references an account transaction.");
        FinanceTransactionId = transactionId;
    }

    public void LinkAccountTransaction(AccountTransactionId transactionId)
    {
        if (FinanceTransactionId is not null)
            throw new InvalidOperationException("The legacy payment link must be migrated first.");
        AccountTransactionId = transactionId;
    }

    public void RemoveAccountTransaction() => AccountTransactionId = null;

    public void RemoveFinanceTransaction() => FinanceTransactionId = null;

    public FinanceTransactionId? ChangeBoughtStatus(bool bought)
    {
        if (Bought == bought)
            return null;

        Bought = bought;
        return FinanceTransactionId;
    }
}
