namespace Orbita.Contracts.ApiDto.Wallet.Responses;

public sealed class AccountTransferResponse
{
    public string Id { get; init; } = default!;
    public AccountTransactionResponse Outgoing { get; init; } = default!;
    public AccountTransactionResponse Incoming { get; init; } = default!;
}
