using Orbita.Domain.Entities;
namespace Orbita.Application.Helpers;

public static class LegacyFinanceProjection
{
    public static long ToKopecks(decimal rub)
    {
        var scaled = rub * 100m;
        if (decimal.Truncate(scaled) != scaled)
            throw new InvalidOperationException("The legacy API requires whole kopecks.");
        return checked((long)scaled);
    }

    public static FinanceTransaction ToLegacy(AccountTransaction transaction) => FinanceTransaction.Restore(
        new(transaction.Id.Id), transaction.CreatorId, transaction.TeamId, transaction.CategoryId,
        transaction.Title, ToKopecks(transaction.Amount),
        transaction.OccurredOn.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), transaction.AccountId is not null);
}
