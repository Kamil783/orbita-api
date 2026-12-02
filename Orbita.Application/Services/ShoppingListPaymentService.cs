using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;
using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Application.Services;

/// <summary>Called inside the list's UnitOfWork so payment and item changes commit together.</summary>
public sealed class ShoppingListPaymentService(
    IAccountService accounts, IAccountTransactionRepository transactions) : IShoppingListPaymentService
{
    public async Task<Result> SyncAsync(Guid userId, ShoppingList list, ShoppingListItem item, CancellationToken ct = default)
    {
        if (!list.UsesAccountLedger || item.ListId != list.Id || item.FinanceTransactionId is not null)
            return Result.Conflict("The shopping list and its payment links must be migrated together.");
        if (item.Price is null or <= 0)
            return await CancelAsync(userId, list, item, ct);

        if (item.AccountTransactionId is null)
        {
            var created = await accounts.CreateTransactionAsync(userId, list.AccountId?.Id, null,
                item.Name, -item.Price.Value / 100m, null, "RUB", ct);
            if (!created.IsSuccess)
                return Result.Fail(created.Error!.Message, created.Error.Type);
            item.LinkAccountTransaction(new AccountTransactionId(created.Value!.Id.Id));
            return Result.Ok();
        }

        var transaction = await transactions.GetAsync(item.AccountTransactionId.Id, ct);
        if (transaction is null)
            return Result.Conflict("The linked payment is missing; reload the shopping list.");
        var validation = ValidatePayment(list, transaction);
        if (!validation.IsSuccess) return validation;
        var updated = await accounts.UpdateTransactionAsync(userId, transaction.Id.Id,
            transaction.CategoryId?.Id, item.Name, -item.Price.Value / 100m, null, ct);
        return updated.IsSuccess ? Result.Ok() : Result.Fail(updated.Error!.Message, updated.Error.Type);
    }

    public async Task<Result> CancelAsync(Guid userId, ShoppingList list, ShoppingListItem item, CancellationToken ct = default)
    {
        if (!list.UsesAccountLedger || item.ListId != list.Id || item.FinanceTransactionId is not null)
            return Result.Conflict("The shopping list and its payment links must be migrated together.");
        if (item.AccountTransactionId is null) return Result.Ok();
        var transaction = await transactions.GetAsync(item.AccountTransactionId.Id, ct);
        if (transaction is not null)
        {
            var validation = ValidatePayment(list, transaction);
            if (!validation.IsSuccess) return validation;
            var deleted = await accounts.DeleteTransactionAsync(userId, transaction.Id.Id, ct);
            if (!deleted.IsSuccess && deleted.Error!.Type != ErrorType.NotFound)
                return Result.Fail(deleted.Error!.Message, deleted.Error.Type);
        }
        item.RemoveAccountTransaction();
        return Result.Ok();
    }

    private static Result ValidatePayment(ShoppingList list, AccountTransaction transaction)
    {
        if (transaction.TeamId != list.TeamId)
            return Result.Forbidden("Access denied.");
        // Existing payments keep their actual source, which may differ from the list's planned source.
        // AccountService enforces modification rights against the payment's own account or author.
        if (transaction.CurrencyCode != "RUB"
            || transaction.Kind != AccountTransactionKind.Expense)
            return Result.Conflict("The linked payment no longer matches the shopping list.");
        return Result.Ok();
    }
}
