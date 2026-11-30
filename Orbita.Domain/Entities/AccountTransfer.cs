using Orbita.Domain.ValueObjects;

namespace Orbita.Domain.Entities;

/// <summary>A pair of account operations created atomically; amounts are in their respective currencies.</summary>
public sealed class AccountTransfer
{
    public Guid Id { get; }
    public AccountTransaction Outgoing { get; }
    public AccountTransaction Incoming { get; }

    private AccountTransfer(Guid id, AccountTransaction outgoing, AccountTransaction incoming)
        => (Id, Outgoing, Incoming) = (id, outgoing, incoming);

    public static AccountTransfer Create(
        Account from, Account to, UserId creatorId, string title,
        decimal fromAmount, decimal toAmount, DateOnly occurredOn,
        Currency fromCurrency, Currency toCurrency)
    {
        if (from.Id == to.Id)
            throw new ArgumentException("Source and destination accounts must be different.");
        if (from.TeamId != to.TeamId)
            throw new ArgumentException("Both accounts must belong to the same team.");
        if (from.CurrencyCode != fromCurrency.Code || to.CurrencyCode != toCurrency.Code)
            throw new ArgumentException("Transfer currencies must match their accounts.");
        ValidateAmount(fromAmount, nameof(fromAmount));
        ValidateAmount(toAmount, nameof(toAmount));
        if (from.CurrencyCode == to.CurrencyCode && fromAmount != toAmount)
            throw new ArgumentException("Amounts must match for a transfer in the same currency. Record fees separately.");

        var id = Guid.NewGuid();
        var outgoing = AccountTransaction.CreateTransferLeg(
            from.Id, creatorId, from.TeamId, title, -fromAmount, occurredOn, fromCurrency, id);
        var incoming = AccountTransaction.CreateTransferLeg(
            to.Id, creatorId, to.TeamId, title, toAmount, occurredOn, toCurrency, id);
        return new AccountTransfer(id, outgoing, incoming);
    }

    private static void ValidateAmount(decimal amount, string parameter)
    {
        if (amount <= 0 || decimal.Round(amount, 8) != amount)
            throw new ArgumentOutOfRangeException(parameter, "Transfer amounts must be positive with at most 8 decimal places.");
    }
}
