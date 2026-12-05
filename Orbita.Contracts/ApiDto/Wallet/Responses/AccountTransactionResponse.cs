namespace Orbita.Contracts.ApiDto.Wallet.Responses;

public sealed class AccountTransactionResponse
{
    public long Version { get; set; }
    public string Id { get; init; } = default!;
    public string? AccountId { get; init; }
    public string CreatorId { get; init; } = default!;
    public string? CategoryId { get; init; }
    public string Title { get; init; } = default!;
    /// <summary>
    /// Знаковая сумма в валюте счёта.
    /// </summary>
    public decimal Amount { get; init; }
    public string Kind { get; init; } = default!;
    public string? TransferGroupId { get; init; }
    /// <summary>
    /// Legacy alias for OccurredOn, formatted as YYYY-MM-DD.
    /// </summary>
    public string Date { get; init; } = default!;
    /// <summary>Legacy sorting value: OccurredOn at midnight UTC, in Unix milliseconds.</summary>
    public long Timestamp { get; init; }
    public string CurrencyCode { get; init; } = default!;
    /// <summary>Fixed RUB estimate; null when the source rate was unavailable.</summary>
    public decimal? AmountRub { get; init; }
    /// <summary>Roubles per one currency unit (already divided by nominal).</summary>
    public decimal? RateToRub { get; init; }
    /// <summary>Source rate fetch time in Unix milliseconds; null for RUB or an unknown rate.</summary>
    public long? RateAt { get; init; }
    public bool IsRateApproximate { get; init; }
    public DateOnly OccurredOn { get; init; }
    /// <summary>Record creation time in Unix milliseconds; immutable.</summary>
    public long CreatedAt { get; init; }
    /// <summary>Last modification time in Unix milliseconds.</summary>
    public long UpdatedAt { get; init; }
}
