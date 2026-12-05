namespace Orbita.Contracts.ApiDto.Wallet.Requests;

public sealed class CreateAccountRequest
{
    public required string Name { get; set; }
    public required string CurrencyCode { get; set; }
    public required decimal Balance { get; set; }
    public bool IncludeInTotal { get; set; } = true;
    public string Scope { get; set; } = "personal";
}
