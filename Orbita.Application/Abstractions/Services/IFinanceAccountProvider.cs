using Orbita.Domain.Entities;
namespace Orbita.Application.Abstractions.Services;

public interface IFinanceAccountProvider
{
    Task<Account> EnsureAsync(Guid teamId, CancellationToken ct = default);
}
