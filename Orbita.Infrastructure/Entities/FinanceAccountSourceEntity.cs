namespace Orbita.Infrastructure.Entities;

/// <summary>Historical sources included by the legacy Finance projection, independent of the current default.</summary>
public sealed class FinanceAccountSourceEntity
{
    public Guid AccountId { get; set; }
    public Guid TeamId { get; set; }
}
