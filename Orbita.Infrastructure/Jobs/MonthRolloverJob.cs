using Microsoft.Extensions.Logging;
using Orbita.Application.Abstractions.Jobs;
using Orbita.Application.Abstractions.Repositories;

namespace Orbita.Infrastructure.Jobs;

/// <summary>Records the first actual observation in each UTC month, including teams without a finance-budget binding.</summary>
public class MonthRolloverJob(IAccountBalanceHistoryRepository history, TimeProvider clock,
    ILogger<MonthRolloverJob> logger) : IDailyJob
{
    public string Name => "MonthRollover";
    public async Task ExecuteAsync(CancellationToken ct)
    {
        foreach (var teamId in await history.GetTeamIdsAsync(ct))
        {
            try
            {
                if (await history.CaptureMonthAsync(teamId, clock.GetUtcNow().UtcDateTime, ct))
                    logger.LogInformation("Recorded monthly account balance snapshot for team {TeamId}.", teamId);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) { logger.LogError(ex, "Could not capture balances for team {TeamId}; continuing.", teamId); }
        }
    }
}
