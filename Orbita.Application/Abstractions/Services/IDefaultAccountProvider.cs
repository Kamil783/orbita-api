using Orbita.Domain.Entities;
using Orbita.Application.Models.Results;

namespace Orbita.Application.Abstractions.Services;

public interface IDefaultAccountProvider
{
    Task<Account> EnsureAsync(Guid userId, Guid teamId, CancellationToken ct = default);
    Task<Result<Account>> SetAsync(Guid userId, Guid teamId, Guid accountId, CancellationToken ct = default);
}
