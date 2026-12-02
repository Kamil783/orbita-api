namespace Orbita.Contracts.ApiDto.Wallet.Requests;

public sealed class SetDefaultAccountRequest
{
    public required Guid AccountId { get; set; }
}
