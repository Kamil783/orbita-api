namespace Orbita.Contracts.ApiDto.Wallet.Requests;

/// <summary>
/// Для Title, Amount, Date и OccurredOn null сохраняет прежнее значение; для CategoryId очищает поле.
/// Для смены счёта операцию нужно удалить и создать заново.
/// </summary>
public sealed class UpdateAccountTransactionRequest
{
    /// <summary>Version returned by the API. Omit only for legacy clients.</summary>
    public long? Version { get; set; }
    public string? Title { get; set; }
    public decimal? Amount { get; set; }
    public Guid? CategoryId { get; set; }
    /// <summary>Legacy alias for OccurredOn; only the calendar date is used.</summary>
    public DateTime? Date { get; set; }
    public DateOnly? OccurredOn { get; set; }
}
