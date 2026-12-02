namespace Orbita.Contracts.ApiDto.Wallet.Requests;

/// <summary>
/// PATCH-семантика: null = не трогать поле.
/// </summary>
public sealed class UpdateAccountRequest
{
    public bool? IncludeInTotal { get; set; }
    public bool? IsArchived { get; set; }
    public string? Name { get; set; }
    public string? CurrencyCode { get; set; }
    /// <summary>Legacy field. A different balance is rejected; use the adjustment workflow.</summary>
    public decimal? Balance { get; set; }
}
