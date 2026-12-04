using Orbita.Domain.Entities;
namespace Orbita.Application.Abstractions.Repositories;
/// <summary>Read-only projection of the current budget account; capital history belongs to account snapshots.</summary>
public interface IFinanceBalanceRepository
{
    Task<FinanceBalance?> GetAsync(Guid teamId, CancellationToken ct = default);
    Task<FinanceBalance> EnsureAsync(Guid teamId, CancellationToken ct = default);
}
