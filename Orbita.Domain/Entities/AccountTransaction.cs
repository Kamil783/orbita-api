using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Domain.Entities;

/// <summary>
/// Финансовая операция с необязательной привязкой к <see cref="Account"/>.
/// меняет баланс привязанного счёта. Без счёта хранит только факт дохода или расхода.
/// </summary>
public class AccountTransaction
{
    public AccountTransactionId Id { get; private set; } = default!;
    /// <summary>Monotonically increasing revision used for optimistic concurrency.</summary>
    public long Version { get; private set; } = 1;
    public AccountId? AccountId { get; private set; }
    public UserId CreatorId { get; private set; } = default!;
    public TeamId TeamId { get; private set; } = default!;
    public FinanceCategoryId? CategoryId { get; private set; }
    public string Title { get; private set; } = default!;
    /// <summary>
    /// Знаковая сумма в валюте счёта. Отрицательная - расход, положительная - поступление.
    /// </summary>
    public decimal Amount { get; private set; }
    public AccountTransactionKind Kind { get; private set; }
    public Guid? TransferGroupId { get; private set; }
    public string CurrencyCode { get; private set; } = default!;
    public decimal? AmountRub { get; private set; }
    /// <summary>Roubles per one currency unit, fixed when the operation is recorded.</summary>
    public decimal? RateToRub { get; private set; }
    /// <summary>When the source rate was fetched; not a historical rate date.</summary>
    public DateTime? RateAt { get; private set; }
    /// <summary>True for estimates using the available foreign-currency rate, including unknown rates.</summary>
    public bool IsRateApproximate { get; private set; }
    public DateOnly OccurredOn { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private AccountTransaction() { }

    public static AccountTransaction Create(
        AccountId? accountId,
        UserId creatorId,
        TeamId teamId,
        FinanceCategoryId? categoryId,
        string title,
        decimal amount,
        DateOnly occurredOn,
        Currency currency)
    {
        ValidateTitle(title);
        ValidateAmount(amount);

        ArgumentNullException.ThrowIfNull(currency);
        var rate = currency.Code == "RUB" ? 1m
            : currency.RateToRub is > 0 && currency.Nominal > 0
                ? decimal.Round(currency.RateToRub.Value / currency.Nominal, 18, MidpointRounding.AwayFromZero)
                : (decimal?)null;
        if (rate is <= 0) rate = null;
        var now = DateTime.UtcNow;
        return new AccountTransaction
        {
            Id = new AccountTransactionId(Guid.NewGuid()),
            AccountId = accountId,
            CreatorId = creatorId,
            TeamId = teamId,
            CategoryId = categoryId,
            Title = title.Trim(),
            Amount = amount,
            Kind = amount < 0 ? AccountTransactionKind.Expense : AccountTransactionKind.Income,
            CurrencyCode = currency.Code,
            RateToRub = rate,
            AmountRub = ConvertToRub(amount, rate),
            RateAt = currency.Code == "RUB" || rate is null ? null : currency.RateFetchedAt,
            IsRateApproximate = currency.Code != "RUB",
            OccurredOn = occurredOn,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public static AccountTransaction CreateAdjustment(
        AccountId accountId, UserId creatorId, TeamId teamId,
        string title, decimal amount, DateOnly occurredOn, Currency currency)
    {
        ArgumentNullException.ThrowIfNull(accountId);
        var transaction = Create(accountId, creatorId, teamId, null, title, amount, occurredOn, currency);
        transaction.Kind = AccountTransactionKind.Adjustment;
        return transaction;
    }

    internal static AccountTransaction CreateTransferLeg(
        AccountId accountId, UserId creatorId, TeamId teamId,
        string title, decimal amount, DateOnly occurredOn, Currency currency, Guid transferGroupId)
    {
        ArgumentNullException.ThrowIfNull(accountId);
        if (transferGroupId == Guid.Empty)
            throw new ArgumentException("A transfer group is required.", nameof(transferGroupId));
        var transaction = Create(accountId, creatorId, teamId, null, title, amount, occurredOn, currency);
        transaction.Kind = AccountTransactionKind.Transfer;
        transaction.TransferGroupId = transferGroupId;
        return transaction;
    }

    public static AccountTransaction Restore(
        AccountTransactionId id,
        AccountId? accountId,
        UserId creatorId,
        TeamId teamId,
        FinanceCategoryId? categoryId,
        string title,
        decimal amount,
        DateOnly occurredOn,
        DateTime createdAt,
        DateTime updatedAt,
        string currencyCode, decimal? amountRub, decimal? rateToRub,
        DateTime? rateAt, bool isRateApproximate, AccountTransactionKind kind, Guid? transferGroupId, long version = 1)
    {
        if (version <= 0) throw new ArgumentOutOfRangeException(nameof(version));
        ValidateKind(kind, amount, accountId);
        if (kind == AccountTransactionKind.Transfer
            ? !transferGroupId.HasValue || transferGroupId == Guid.Empty || categoryId is not null
            : transferGroupId.HasValue)
            throw new ArgumentException("Only transfers must have a non-empty transfer group and no category.", nameof(transferGroupId));
        return new AccountTransaction
        {
            Id = id,
            AccountId = accountId,
            CreatorId = creatorId,
            TeamId = teamId,
            CategoryId = categoryId,
            Title = title,
            Amount = amount,
            Kind = kind,
            TransferGroupId = transferGroupId,
            OccurredOn = occurredOn,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt,
            CurrencyCode = currencyCode,
            AmountRub = amountRub,
            RateToRub = rateToRub,
            RateAt = rateAt,
            IsRateApproximate = isRateApproximate,
            Version = version
        };
    }

    public void ChangeSource(Account? account)
    {
        if (Kind is not (AccountTransactionKind.Expense or AccountTransactionKind.Income))
            throw new InvalidOperationException("Only ordinary income and expenses can change their payment source.");
        if (account is not null && (account.TeamId != TeamId || account.CurrencyCode != CurrencyCode || account.IsArchived))
            throw new InvalidOperationException("The new source must be an active account of the same team and currency.");
        AccountId = account?.Id;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetTitle(string title)
    {
        ValidateTitle(title);
        Title = title.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetAmount(decimal amount)
    {
        ValidateAmount(amount);
        var amountRub = ConvertToRub(amount, RateToRub);
        Amount = amount;
        if (Kind is AccountTransactionKind.Expense or AccountTransactionKind.Income)
            Kind = amount < 0 ? AccountTransactionKind.Expense : AccountTransactionKind.Income;
        AmountRub = amountRub;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetCategoryId(FinanceCategoryId? categoryId)
    {
        CategoryId = categoryId;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetOccurredOn(DateOnly occurredOn)
    {
        OccurredOn = occurredOn;
        UpdatedAt = DateTime.UtcNow;
    }

    private static decimal? ConvertToRub(decimal amount, decimal? rate) =>
        rate.HasValue ? decimal.Round(amount * rate.Value, 8, MidpointRounding.AwayFromZero) : null;

    private static void ValidateKind(AccountTransactionKind kind, decimal amount, AccountId? accountId)
    {
        ValidateAmount(amount);
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown transaction kind.");
        if (kind == AccountTransactionKind.Expense && amount >= 0
            || kind == AccountTransactionKind.Income && amount <= 0)
            throw new ArgumentException("The amount sign must match the transaction kind.", nameof(amount));
        if (kind is AccountTransactionKind.Transfer or AccountTransactionKind.Adjustment && accountId is null)
            throw new ArgumentException("Transfers and adjustments require an account.", nameof(accountId));
    }

    private static void ValidateTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.", nameof(title));
        if (title.Trim().Length > 500)
            throw new ArgumentException("Title is too long (max 500).", nameof(title));
    }

    private static void ValidateAmount(decimal amount)
    {
        if (amount == 0m)
            throw new ArgumentException("Amount must be non-zero.", nameof(amount));
    }
}
