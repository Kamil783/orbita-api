namespace Orbita.Infrastructure.Entities;

/// <summary>A frozen task at week closure. No FK to the live task: history survives task deletion.</summary>
public sealed class WeekTaskSnapshotEntity
{
    public Guid WeekId { get; set; }
    public Guid BacklogTaskId { get; set; }
    public string Data { get; set; } = default!;
}
