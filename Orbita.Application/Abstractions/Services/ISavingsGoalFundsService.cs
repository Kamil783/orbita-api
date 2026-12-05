using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;

namespace Orbita.Application.Abstractions.Services;

public interface ISavingsGoalFundsService
{
    Task<Result<SavingsGoal>> MoveAsync(Guid userId, SavingsGoal goal, long amount, bool isTopUp, CancellationToken ct = default);
}
