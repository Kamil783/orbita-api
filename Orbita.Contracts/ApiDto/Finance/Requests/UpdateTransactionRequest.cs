using System.Text.Json.Serialization;

namespace Orbita.Contracts.ApiDto.Finance.Requests;

public sealed class UpdateTransactionRequest
{
    private string? _categoryId;
    public string? CategoryId { get => _categoryId; set { _categoryId = value; HasCategoryId = true; } }
    [JsonIgnore] public bool HasCategoryId { get; private set; }
    public string? Title { get; set; }
    public long? Amount { get; set; }
    public bool? FromBalance { get; set; }
    public DateTime? Date { get; set; }
}
