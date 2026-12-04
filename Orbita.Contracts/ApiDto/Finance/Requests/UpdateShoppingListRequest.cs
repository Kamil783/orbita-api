using System.Text.Json.Serialization;

namespace Orbita.Contracts.ApiDto.Finance.Requests;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateShoppingListRequest
{
    public string? Name { get; set; }
    private Guid? _accountId;
    /// <summary>Omitted keeps the planned source; explicit null means no account.</summary>
    public Guid? AccountId { get => _accountId; set { _accountId = value; HasAccountId = true; } }
    [JsonIgnore] public bool HasAccountId { get; private set; }
    public bool? Pinned { get; set; }
}
