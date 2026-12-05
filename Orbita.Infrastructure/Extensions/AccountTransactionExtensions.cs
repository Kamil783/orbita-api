using Orbita.Domain.Entities;
using Orbita.Domain.ValueObjects;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Extensions;

public static class AccountTransactionExtensions
{
    public static AccountTransactionEntity ToEntity(this AccountTransaction t) => new()
    {
        Id = t.Id.Id,
        AccountId = t.AccountId?.Id,
        CreatorId = t.CreatorId.Id,
        TeamId = t.TeamId.Id,
        CategoryId = t.CategoryId?.Id,
        Title = t.Title,
        Amount = t.Amount,
        Version = t.Version,
        Kind = t.Kind,
        TransferGroupId = t.TransferGroupId,
        CurrencyCode = t.CurrencyCode,
        AmountRub = t.AmountRub,
        RateToRub = t.RateToRub,
        RateAt = t.RateAt,
        IsRateApproximate = t.IsRateApproximate,
        OccurredOn = t.OccurredOn,
        CreatedAt = t.CreatedAt,
        UpdatedAt = t.UpdatedAt
    };

    public static AccountTransaction ToDomain(this AccountTransactionEntity e) =>
        AccountTransaction.Restore(
            new AccountTransactionId(e.Id),
            e.AccountId.HasValue ? new AccountId(e.AccountId.Value) : null,
            new UserId(e.CreatorId),
            new TeamId(e.TeamId),
            e.CategoryId.HasValue ? new FinanceCategoryId(e.CategoryId.Value) : null,
            e.Title,
            e.Amount,
            e.OccurredOn,
            e.CreatedAt,
            e.UpdatedAt,
            e.CurrencyCode, e.AmountRub, e.RateToRub, e.RateAt, e.IsRateApproximate, e.Kind, e.TransferGroupId, e.Version);
}
