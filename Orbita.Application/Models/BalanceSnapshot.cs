namespace Orbita.Application.Models;

/// <summary>A real observation, not a reconstructed month-end balance. PeriodStart is its monthly bucket.</summary>
public sealed record BalanceSnapshot(Guid Id, DateOnly PeriodStart, DateTime CapturedAt,
    decimal TotalRub, int UnvaluedAccountCount, IReadOnlyList<BalanceSnapshotItem> Items)
{
    public bool IsComplete => UnvaluedAccountCount == 0;
    public bool IsDelayed => DateOnly.FromDateTime(CapturedAt) > PeriodStart;
}

public sealed record BalanceSnapshotItem(Guid AccountId, string Name, string CurrencyCode, decimal Balance,
    decimal? RateToRub, int Nominal, DateTime? RateAt, decimal? BalanceRub, bool IncludeInTotal, bool IsArchived);

public sealed record BalanceTrend(DateOnly PeriodStart, DateTime? ReferenceCapturedAt, decimal? ReferenceTotalRub,
    decimal? ChangeRub, decimal? ChangePercent, bool CanCompare, bool CompositionChanged,
    int UnvaluedAccountCount, int ReferenceUnvaluedAccountCount, string? UnavailableReason)
{
    public static BalanceTrend Calculate(DateOnly period, decimal currentTotalRub,
        IReadOnlyCollection<Guid> includedAccountIds, int unvalued, BalanceSnapshot? reference)
    {
        var changed = reference is not null && !includedAccountIds.ToHashSet().SetEquals(reference.Items
            .Where(x => x.IncludeInTotal && !x.IsArchived).Select(x => x.AccountId));
        var reason = reference is null ? "noSnapshot"
            : unvalued > 0 || !reference.IsComplete ? "missingRates"
            : changed ? "accountSetChanged" : null;
        var comparable = reason is null;
        decimal? change = comparable ? currentTotalRub - reference!.TotalRub : null;
        decimal? percent = null;
        if (comparable && reference!.TotalRub != 0)
        {
            try { percent = change / Math.Abs(reference.TotalRub) * 100m; }
            catch (OverflowException) { /* The absolute change is still useful for a tiny reference balance. */ }
        }
        return new(period, reference?.CapturedAt, reference?.IsComplete == true ? reference.TotalRub : null,
            change, percent, comparable, changed, unvalued, reference?.UnvaluedAccountCount ?? 0, reason);
    }
}
