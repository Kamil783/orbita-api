using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Domain.Entities;

/// <summary>
/// Счёт в одной неизменяемой валюте. Видимость определяется командой, права изменения —
/// областью счёта и владельцем. Остаток хранится с точностью до восьми знаков;
/// начальный остаток и операции образуют единый реестр.
/// </summary>
public class Account
{
    public AccountId Id { get; private set; } = default!;
    public UserId CreatorId { get; private set; } = default!;
    public TeamId TeamId { get; private set; } = default!;
    public string Name { get; private set; } = default!;
    public string CurrencyCode { get; private set; } = default!;
    public decimal Balance { get; private set; }
    public decimal OpeningBalance { get; private set; }
    public bool IncludeInTotal { get; private set; } = true;
    public bool IsArchived { get; private set; }
    public AccountScope Scope { get; private set; }
    public UserId? OwnerUserId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Account() { }

    public static Account Create(
        UserId creatorId, TeamId teamId, string name, 
        string currencyCode, decimal balance, AccountScope scope, UserId? ownerUserId)
    {
        ValidateName(name);
        ValidateCurrencyCode(currencyCode);
        ValidateAccountScope(scope, ownerUserId);

        var now = DateTime.UtcNow;
        return new Account
        {
            Id = new AccountId(Guid.NewGuid()),
            CreatorId = creatorId,
            TeamId = teamId,
            Name = name.Trim(),
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            Balance = balance,
            OpeningBalance = balance,
            Scope = scope,
            OwnerUserId = ownerUserId,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public static Account Restore(
        AccountId id, UserId creatorId, TeamId teamId,
        string name, string currencyCode, decimal balance, decimal openingBalance,
        AccountScope scope, UserId? ownerUserId,
        DateTime createdAt, DateTime updatedAt, bool includeInTotal = true, bool isArchived = false)
    {
        ValidateAccountScope(scope, ownerUserId);
        return new Account
        {
            Id = id,
            CreatorId = creatorId,
            TeamId = teamId,
            Name = name,
            CurrencyCode = currencyCode,
            Balance = balance,
            OpeningBalance = openingBalance,
            Scope = scope,
            OwnerUserId = ownerUserId,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt,
            IncludeInTotal = includeInTotal,
            IsArchived = isArchived
        };
    }

    public void Update(string? name, string? currencyCode)
    {
        if (name is not null)
        {
            ValidateName(name);
            Name = name.Trim();
        }

        if (currencyCode is not null)
        {
            ValidateCurrencyCode(currencyCode);
            if (currencyCode.Trim().ToUpperInvariant() != CurrencyCode)
                throw new InvalidOperationException("Account currency cannot be changed after creation.");
        }

        UpdatedAt = DateTime.UtcNow;
    }

    public void SetIncludeInTotal(bool include)
    {
        IncludeInTotal = include;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetArchived(bool archived)
    {
        if (archived && Balance != 0m)
            throw new InvalidOperationException("Only an account with a zero balance can be archived.");
        IsArchived = archived;
        UpdatedAt = DateTime.UtcNow;
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));
        if (name.Trim().Length > 100)
            throw new ArgumentException("Name is too long (max 100).", nameof(name));
    }

    private static void ValidateCurrencyCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Currency code is required.", nameof(code));
        if (code.Trim().Length is < 1 or > 10)
            throw new ArgumentException("Currency code length must be 1..10.", nameof(code));
    }

    private static void ValidateAccountScope(AccountScope scope, UserId? ownerUserId)
    {
        if(scope != AccountScope.Personal && scope != AccountScope.Shared)
            throw new ArgumentOutOfRangeException(nameof(scope), scope, "Account scope must be Personal or Shared.");
        if (scope == AccountScope.Shared && ownerUserId is not null)
            throw new ArgumentException("A shared account must not have an owner.", nameof(ownerUserId));
        if (scope == AccountScope.Personal && ownerUserId is null)
            throw new ArgumentException("A personal account must have an owner.", nameof(ownerUserId));
    }
}
