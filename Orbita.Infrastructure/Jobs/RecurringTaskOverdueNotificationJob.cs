using Microsoft.Extensions.Logging;
using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Jobs;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Enums;

namespace Orbita.Infrastructure.Jobs;

/// <summary>
/// Ежечасно проверяет просроченные повторяющиеся задачи и уведомляет создателя раз в сутки.
/// Ежемесячный сброс очищает отметку об уведомлении и статус выполнения.
/// </summary>
public class RecurringTaskOverdueNotificationJob(
    IRecurringTaskRepository recurringTaskRepository,
    INotificationDispatcher notificationDispatcher,
    IUnitOfWork unitOfWork,
    ILogger<RecurringTaskOverdueNotificationJob> logger) : IDailyJob
{
    public string Name => "RecurringTaskOverdueNotification";

    public async Task ExecuteAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var tasks = await recurringTaskRepository.GetOverdueNotNotifiedTodayAsync(now, ct);

        foreach (var task in tasks)
        {
            try
            {
                await unitOfWork.ExecuteAsync(async token =>
                {
                    var dueDay = task.EffectiveDueDay(now);
                    var message = task.Description is null
                        ? $"Ежемесячная задача «{task.Title}» просрочена (срок — {dueDay} число месяца, сегодня {now.Day})."
                        : $"Ежемесячная задача «{task.Title}» просрочена (срок — {dueDay} число месяца, сегодня {now.Day}). {task.Description}";

                    await notificationDispatcher.SendAsync(
                        task.CreatorId.Id,
                        NotificationType.Alert,
                        title: "Ежемесячная задача просрочена",
                        message: message,
                        pushOverHub: true,
                        token);

                    task.MarkOverdueNotified(now);
                    await recurringTaskRepository.UpdateAsync(task, token);

                    return Result.Ok();
                }, ct);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Recurring task overdue notification failed for task {TaskId}; continuing.",
                    task.Id.Id);
            }
        }
    }
}
