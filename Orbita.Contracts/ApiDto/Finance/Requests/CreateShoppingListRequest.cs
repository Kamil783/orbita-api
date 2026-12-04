using System.Text.Json.Serialization;

namespace Orbita.Contracts.ApiDto.Finance.Requests;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateShoppingListRequest
{
    public required string Name { get; set; }
    public required Guid? AccountId { get; set; }
}
