namespace Orbita.Infrastructure.Entities;

public sealed class IdempotentRequestEntity
{
    public Guid UserId { get; set; }
    public string Operation { get; set; } = "";
    public string Key { get; set; } = "";
    public string PayloadHash { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public int? StatusCode { get; set; }
    public string? Body { get; set; }
}
