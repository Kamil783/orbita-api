using Orbita.Domain.Enums;

namespace Orbita.Infrastructure.Entities;

public class AccountTransactionEntity
{
    public Guid Id { get; set; }
    public Guid? AccountId { get; set; }
    public Guid CreatorId { get; set; }
    public Guid TeamId { get; set; }
    public Guid? CategoryId { get; set; }
    public string Title { get; set; } = default!;
    public long Version { get; set; } = 1;
    public decimal Amount { get; set; }
    public AccountTransactionKind Kind { get; set; }
    public Guid? TransferGroupId { get; set; }
    public string CurrencyCode { get; set; } = default!;
    public decimal? AmountRub { get; set; }
    /// <summary>Roubles per one currency unit, fixed when the operation is recorded.</summary>
    public decimal? RateToRub { get; set; }
    /// <summary>When the source rate was fetched; not a historical rate date.</summary>
    public DateTime? RateAt { get; set; }
    /// <summary>True for estimates using the available foreign-currency rate, including unknown rates.</summary>
    public bool IsRateApproximate { get; set; }
    public DateOnly OccurredOn { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public AccountEntity? Account { get; set; }
}
