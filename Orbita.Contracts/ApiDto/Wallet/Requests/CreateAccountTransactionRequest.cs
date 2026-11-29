namespace Orbita.Contracts.ApiDto.Wallet.Requests;

public sealed class CreateAccountTransactionRequest
{
    public required Guid AccountId { get; set; }
    public required string Title { get; set; }
    /// <summary>
    /// Знаковая сумма: отрицательное - расход, положительное - поступление. Не может быть 0.
    /// </summary>
    public required decimal Amount { get; set; }
    public Guid? CategoryId { get; set; }
    /// <summary>
    /// Legacy alias for OccurredOn; only the calendar date is used.
    /// </summary>
    public DateTime? Date { get; set; }
    /// <summary>Business date (YYYY-MM-DD). Defaults to the current UTC date.</summary>
    public DateOnly? OccurredOn { get; set; }
}
