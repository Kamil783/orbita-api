namespace Orbita.Contracts.ApiDto.Wallet.Requests;

/// <summary>Records a signed balance correction in the account currency.</summary>
public sealed class CreateAccountAdjustmentRequest
{
    public required string Title { get; set; }
    /// <summary>Delta, not the target balance. Positive adds funds; negative removes funds. Must be non-zero.</summary>
    public required decimal Amount { get; set; }
    /// <summary>Business date. Defaults to the current UTC date.</summary>
    public DateOnly? OccurredOn { get; set; }
}
