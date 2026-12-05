namespace Orbita.Contracts.ApiDto.Wallet.Requests;

public sealed class CreateAccountTransferRequest
{
    public required Guid FromAccountId { get; set; }
    public required Guid ToAccountId { get; set; }
    /// <summary>Positive amount debited in the source currency, at most 8 decimal places.</summary>
    public required decimal FromAmount { get; set; }
    /// <summary>Positive amount credited in the destination currency; equal to FromAmount for the same currency.</summary>
    public required decimal ToAmount { get; set; }
    public required string Title { get; set; }
    public DateOnly? OccurredOn { get; set; }
}
