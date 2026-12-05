namespace Orbita.Contracts.ApiDto.Wallet.Responses;

public sealed class AccountResponse
{
    public string Id { get; init; } = default!;
    public string Name { get; init; } = default!;
    public string CurrencyCode { get; init; } = default!;
    public bool IncludeInTotal { get; init; }
    public bool IsArchived { get; init; }
    public decimal Balance { get; init; }
    public decimal OpeningBalance { get; init; }
    public string Scope { get; init; } = default!;
    public string? OwnerUserId { get; init; }
    public long CreatedAt { get; init; }
    public long UpdatedAt { get; init; }
}
