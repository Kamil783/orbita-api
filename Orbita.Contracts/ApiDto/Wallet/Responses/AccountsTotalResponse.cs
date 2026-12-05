namespace Orbita.Contracts.ApiDto.Wallet.Responses;

public sealed class AccountsTotalResponse
{
    public decimal TotalRub { get; init; }
    public BalanceTrendResponse Trend { get; init; } = default!;
    public List<AccountTotalItemResponse> Items { get; init; } = [];
}

public sealed class AccountTotalItemResponse
{
    public string Id { get; init; } = default!;
    public string Name { get; init; } = default!;
    public string CurrencyCode { get; init; } = default!;
    public bool IncludeInTotal { get; init; }
    public bool IsArchived { get; init; }
    public decimal Balance { get; init; }
    /// <summary>
    /// Сколько это в рублях по последнему курсу. null - для валюты нет курса.
    /// </summary>
    public decimal? ConvertedRub { get; init; }
}

public sealed record BalanceTrendResponse(DateOnly PeriodStart, DateTime? ReferenceCapturedAt, decimal? ReferenceTotalRub,
    decimal? ChangeRub, decimal? ChangePercent, bool CanCompare, bool CompositionChanged,
    int UnvaluedAccountCount, int ReferenceUnvaluedAccountCount, string? UnavailableReason);
