namespace Orbita.Application.Abstractions;

public sealed record IdempotencyClaim(bool IsNew, string PayloadHash, int? StatusCode, string? Body);

/// <summary>Used within the same UnitOfWork as the protected command.</summary>
public interface IIdempotencyStore
{
    Task<IdempotencyClaim> BeginAsync(Guid userId, string operation, string key, string payloadHash, CancellationToken ct);
    Task CompleteAsync(Guid userId, string operation, string key, int statusCode, string body, CancellationToken ct);
}
