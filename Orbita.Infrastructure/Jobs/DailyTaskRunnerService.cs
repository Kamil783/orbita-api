using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Orbita.Application.Abstractions.Jobs;

namespace Orbita.Infrastructure.Jobs;

public class DailyTaskRunnerService(IServiceScopeFactory scopeFactory, ILogger<DailyTaskRunnerService> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("DailyTaskRunner started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                int jobCount;
                await using (var discoveryScope = scopeFactory.CreateAsyncScope())
                    jobCount = discoveryScope.ServiceProvider.GetServices<IDailyJob>().Count();

                // Отдельный scope на каждую джобу: иначе они делят DbContext и UnitOfWork,
                // и незакрытая транзакция или разросшийся трекер одной ломают следующие.
                // Порядок GetServices повторяет порядок регистрации, поэтому индекс стабилен.
                for (var i = 0; i < jobCount; i++)
                {
                    await using var jobScope = scopeFactory.CreateAsyncScope();
                    var job = jobScope.ServiceProvider.GetServices<IDailyJob>().ElementAt(i);

                    try
                    {
                        await job.ExecuteAsync(stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Daily job '{JobName}' failed", job.Name);
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "DailyTaskRunner iteration failed");
            }

            await Task.Delay(CheckInterval, stoppingToken);
        }

        logger.LogInformation("DailyTaskRunner stopped");
    }
}
