namespace Orbita.Contracts.ApiDto.Wallet.Requests;

public class TransactionQueryRequest
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public Guid? AccountId { get; set; }
    public Guid? CategoryId { get; set; }
    public bool WithoutCategory { get; set; }
    public bool WithoutAccount { get; set; }
    public Guid? CreatorId { get; set; }
    public string? Kind { get; set; }
    public string? Scope { get; set; }
}

public sealed class TransactionPageRequest : TransactionQueryRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}
