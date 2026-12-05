using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Services;

public sealed class IdempotencyStore(OrbitaDbContext db) : IIdempotencyStore
{
    public async Task<IdempotencyClaim> BeginAsync(Guid userId, string operation, string key, string payloadHash, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Idempotency requires an active transaction.");
        // A competing INSERT waits for the first transaction; rolled-back commands leave no cached result.
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "IdempotentRequests" ("UserId", "Operation", "Key", "PayloadHash", "CreatedAt")
            VALUES ({userId}, {operation}, {key}, {payloadHash}, {DateTime.UtcNow})
            ON CONFLICT ("UserId", "Operation", "Key") DO NOTHING
            """, ct);
        if (inserted == 1) return new(true, payloadHash, null, null);
        var existing = await db.IdempotentRequests.AsNoTracking()
            .SingleAsync(x => x.UserId == userId && x.Operation == operation && x.Key == key, ct);
        return new(false, existing.PayloadHash, existing.StatusCode, existing.Body);
    }

    public async Task CompleteAsync(Guid userId, string operation, string key, int statusCode, string body, CancellationToken ct)
    {
        var affected = await db.IdempotentRequests
            .Where(x => x.UserId == userId && x.Operation == operation && x.Key == key)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.StatusCode, statusCode)
                .SetProperty(x => x.Body, body), ct);
        if (affected != 1) throw new InvalidOperationException("Idempotency reservation was lost.");
    }
}
