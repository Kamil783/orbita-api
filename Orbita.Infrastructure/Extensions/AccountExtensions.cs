using Orbita.Domain.Entities;
using Orbita.Domain.ValueObjects;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Extensions;

public static class AccountExtensions
{
    public static AccountEntity ToEntity(this Account a) => new()
    {
        Id = a.Id.Id,
        CreatorId = a.CreatorId.Id,
        TeamId = a.TeamId.Id,
        Name = a.Name,
        CurrencyCode = a.CurrencyCode,
        Balance = a.Balance,
        OpeningBalance = a.OpeningBalance,
        IncludeInTotal = a.IncludeInTotal,
        IsArchived = a.IsArchived,
        Scope = a.Scope,
        OwnerUserId = a.OwnerUserId?.Id,
        CreatedAt = a.CreatedAt,
        UpdatedAt = a.UpdatedAt
    };

    public static Account ToDomain(this AccountEntity e) =>
        Account.Restore(
            new AccountId(e.Id),
            new UserId(e.CreatorId),
            new TeamId(e.TeamId),
            e.Name,
            e.CurrencyCode,
            e.Balance,
            e.OpeningBalance,
            scope: e.Scope,
            ownerUserId: e.OwnerUserId is Guid ownerId ? new UserId(ownerId) : null,
            e.CreatedAt,
            e.UpdatedAt, includeInTotal: e.IncludeInTotal, isArchived: e.IsArchived);
}
