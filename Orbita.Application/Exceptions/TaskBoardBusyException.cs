namespace Orbita.Application.Exceptions;

/// <summary>Expected contention on a team's board, reported after the transaction has been rolled back.</summary>
public sealed class TaskBoardBusyException(Exception innerException)
    : Exception("The task board is busy. Please try again.", innerException);
