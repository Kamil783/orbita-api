using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models;

namespace Orbita.Application.Abstractions.Repositories;

public interface IAccountBalanceHistoryRepository
{
    Task<IReadOnlyList<Guid>> GetTeamIdsAsync(CancellationToken ct = default);
    /// <summary>Captures all accounts once per UTC month. Missing past months are never fabricated.</summary>
    Task<bool> CaptureMonthAsync(Guid teamId, DateTime utcNow, CancellationToken ct = default);
    Task<AccountsTotal> GetTotalAsync(Guid teamId, DateTime utcNow, CancellationToken ct = default);
    Task<IReadOnlyList<BalanceSnapshot>> GetHistoryAsync(Guid teamId, int take, CancellationToken ct = default);
}
