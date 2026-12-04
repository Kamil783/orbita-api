namespace Orbita.Infrastructure.Entities;

public class AccountBalanceSnapshotEntity
{
    public Guid Id { get; set; }
    public Guid TeamId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateTime CapturedAt { get; set; }
    public decimal TotalRub { get; set; }
    public int UnvaluedAccountCount { get; set; }
    public List<AccountBalanceSnapshotItemEntity> Items { get; set; } = [];
}

public class AccountBalanceSnapshotItemEntity
{
    public Guid SnapshotId { get; set; }
    // Historical identity, intentionally not an FK: deleting an empty account must not erase its observation.
    public Guid AccountId { get; set; }
    public string Name { get; set; } = default!;
    public string CurrencyCode { get; set; } = default!;
    public decimal Balance { get; set; }
    /// <summary>Currency dictionary quote; divide by Nominal to obtain RUB per unit.</summary>
    public decimal? RateToRub { get; set; }
    public int Nominal { get; set; }
    public DateTime? RateAt { get; set; }
    public decimal? BalanceRub { get; set; }
    public bool IncludeInTotal { get; set; }
    public bool IsArchived { get; set; }
}
