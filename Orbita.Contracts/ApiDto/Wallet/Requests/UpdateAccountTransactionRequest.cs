namespace Orbita.Contracts.ApiDto.Wallet.Requests;

/// <summary>
/// Для Title, Amount и Date null сохраняет прежнее значение; для CategoryId очищает поле.
/// Для смены счёта операцию нужно удалить и создать заново.
/// </summary>
public sealed class UpdateAccountTransactionRequest
{
    public string? Title { get; set; }
    public decimal? Amount { get; set; }
    public Guid? CategoryId { get; set; }
    public DateTime? Date { get; set; }
}
