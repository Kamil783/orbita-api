using Orbita.Domain.Entities;
using Orbita.Domain.ValueObjects;

namespace Orbita.Application.Helpers;

public static class FinanceTransactionHelper
{
    public static string ResolveTransactionType(FinanceTransaction transaction, Guid currentUserId)
    {
        if (transaction.IsFromBalance)
            return TransactionTypes.Shared;

        return transaction.CreatorId == new UserId(currentUserId)
            ? TransactionTypes.Personal
            : TransactionTypes.Team;
    }
}
