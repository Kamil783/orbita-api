using Microsoft.Extensions.Logging;
using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Jobs;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Enums;

namespace Orbita.Infrastructure.Jobs;

/// <summary>
/// Ежечасно проверяет сроки обязательных дел и уведомляет всю команду раз в UTC-сутки.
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
        var tasks = await recurringTaskRepository.GetDueNotNotifiedTodayAsync(now, ct);

        foreach (var candidate in tasks)
        {
            try
            {
                await unitOfWork.ExecuteAsync(async token =>
                {
                    var task = await recurringTaskRepository.GetForUpdateAsync(candidate.Id.Id, token);
                    if (task is null || !task.IsDueForReminderOn(now) || task.WasNotifiedOn(now))
                        return Result.Ok();

                    var dueDay = task.EffectiveDueDay(now);
                    var overdue = task.IsOverdueOn(now);
                    var message = overdue
                        ? $"Обязательное дело «{task.Title}» просрочено (срок — {dueDay} число месяца, сегодня {now.Day})."
                        : $"Сегодня срок обязательного дела «{task.Title}» ({dueDay} число месяца).";
                    if (task.Description is not null)
                        message += $" {task.Description}";

                    await notificationDispatcher.SendToTeamAsync(
                        task.TeamId.Id,
                        NotificationType.Alert,
                        title: overdue ? "Обязательное дело просрочено" : "Срок обязательного дела сегодня",
                        message: message,
                        pushOverHub: true,
                        ct: token);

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
                    candidate.Id.Id);
            }
        }
    }
}
