using System.Text.Json.Serialization;

namespace Orbita.Contracts.ApiDto.Wallet.Requests;

/// <summary>Omitted source/category fields are unchanged; explicit null clears the reference.</summary>
public sealed class UpdateAccountTransactionRequest
{
    private Guid? _accountId;
    private Guid? _categoryId;
    /// <summary>Version returned by the API. Omit only for legacy clients.</summary>
    public long? Version { get; set; }
    public Guid? AccountId { get => _accountId; set { _accountId = value; HasAccountId = true; } }
    [JsonIgnore] public bool HasAccountId { get; private set; }
    public Guid? CategoryId { get => _categoryId; set { _categoryId = value; HasCategoryId = true; } }
    [JsonIgnore] public bool HasCategoryId { get; private set; }
    public string? Title { get; set; }
    public decimal? Amount { get; set; }
    /// <summary>Legacy alias for OccurredOn; only the calendar date is used.</summary>
    public DateTime? Date { get; set; }
    public DateOnly? OccurredOn { get; set; }
}
