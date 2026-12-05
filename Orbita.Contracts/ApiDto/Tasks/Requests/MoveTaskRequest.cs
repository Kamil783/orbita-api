namespace Orbita.Contracts.ApiDto.Tasks.Requests;

public sealed class MoveTaskRequest
{
    public Guid TaskId { get; init; }
    public Guid FromColumnId { get; init; }
    public Guid ToColumnId { get; init; }
    /// <summary>Legacy display index. The server identifies the source card by TaskId.</summary>
    public int FromIndex { get; init; }
    /// <summary>Zero-based position in the full team column, used only when no neighbour is supplied.</summary>
    public int ToIndex { get; init; }
    /// <summary>Place before this visible card. Use an anchor when dragging a filtered board.</summary>
    public Guid? BeforeTaskId { get; init; }
    /// <summary>Place after this visible card. Specify at most one anchor.</summary>
    public Guid? AfterTaskId { get; init; }
}
