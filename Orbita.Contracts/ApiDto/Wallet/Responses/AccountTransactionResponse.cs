namespace Orbita.Contracts.ApiDto.Wallet.Responses;

public sealed class AccountTransactionResponse
{
    public string Id { get; init; } = default!;
    public string AccountId { get; init; } = default!;
    public string? CategoryId { get; init; }
    public string Title { get; init; } = default!;
    /// <summary>
    /// Знаковая сумма в валюте счёта.
    /// </summary>
    public decimal Amount { get; init; }
    /// <summary>
    /// Legacy alias for OccurredOn, formatted as YYYY-MM-DD.
    /// </summary>
    public string Date { get; init; } = default!;
    /// <summary>Legacy sorting value: OccurredOn at midnight UTC, in Unix milliseconds.</summary>
    public long Timestamp { get; init; }
    public DateOnly OccurredOn { get; init; }
    /// <summary>Record creation time in Unix milliseconds; immutable.</summary>
    public long CreatedAt { get; init; }
    /// <summary>Last modification time in Unix milliseconds.</summary>
    public long UpdatedAt { get; init; }
}
