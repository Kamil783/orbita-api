using Microsoft.Extensions.Logging;
using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Jobs;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Enums;

namespace Orbita.Infrastructure.Jobs;

/// <summary>
/// Ежечасно уведомляет исполнителей о просроченных задачах без повторной отправки.
/// Изменение DueDate сбрасывает отметку об уведомлении.
/// </summary>
public class OverdueTaskNotificationJob(
    IBacklogTaskRepository backlogTaskRepository,
    ITodoItemRepository board,
    INotificationDispatcher notificationDispatcher,
    IUnitOfWork unitOfWork,
    ILogger<OverdueTaskNotificationJob> logger) : IDailyJob
{
    public string Name => "OverdueTaskNotification";

    private static string DaysWord(int days)
    {
        var mod100 = days % 100;
        if (mod100 is >= 11 and <= 14) return "дней";
        var mod10 = days % 10;
        return mod10 switch
        {
            1 => "день",
            2 or 3 or 4 => "дня",
            _ => "дней"
        };
    }

    public async Task ExecuteAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var overdueTasks = await backlogTaskRepository.GetOverdueUnnotifiedAsync(now, ct);

        foreach (var candidate in overdueTasks)
        {
            try
            {
                await unitOfWork.ExecuteAsync(async token =>
                {
                    await board.LockTeamAsync(candidate.TeamId.Id, token);
                    var task = await backlogTaskRepository.GetAsync(candidate.Id.Id, token);
                    if (task is null || task.IsCompleted || task.IsArchived || task.OverdueNotifiedAt.HasValue
                        || !task.DueDate.HasValue || task.DueDate.Value >= now) return Result.Ok();
                    var assignees = task.Assignees.Select(a => a.Id).Distinct().ToList();

                    var due = task.DueDate!.Value;
                    var dueText = due.ToString("dd.MM.yyyy");
                    var daysOverdue = Math.Max(1, (int)Math.Floor((now.Date - due.Date).TotalDays));
                    var daysWord = DaysWord(daysOverdue);
                    var message = $"Задача «{task.Title}» просрочена. Срок был {dueText}, прошло {daysOverdue} {daysWord}.";

                    foreach (var userId in assignees)
                    {
                        await notificationDispatcher.SendAsync(
                            userId,
                            NotificationType.Alert,
                            title: "Задача просрочена",
                            message: message,
                            pushOverHub: true,
                            token);
                    }

                    // Помечаем как уведомлённую даже если assignees пуст —
                    // иначе job будет каждый час впустую обходить осиротевшие задачи.
                    task.MarkOverdueNotified(now);
                    await backlogTaskRepository.UpdateAsync(task, token);

                    return Result.Ok();
                }, ct);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Overdue notification failed for task {TaskId}; continuing.",
                    candidate.Id.Id);
            }
        }
    }
}
