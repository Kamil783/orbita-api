using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;
using Orbita.Application.Models;
using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Application.Services;

public class AccountService(
    IAccountRepository accountRepository,
    IAccountTransactionRepository accountTransactionRepository,
    ICurrencyRepository currencyRepository,
    IFinanceCategoryRepository categoryRepository,
    ITeamProvider teamProvider,
    ITeamRepository teamRepository,
    ISavingsGoalRepository savingsGoalRepository,
    IShoppingListRepository shoppingListRepository,
    IUnitOfWork unitOfWork,
    IDefaultAccountProvider defaultAccounts,
    IFinanceAccountProvider financeAccounts,
    IFinanceBalanceRepository financeBalances,
    INotificationDispatcher notifications) : IAccountService
{
    public async Task<Result<List<Account>>> GetAsync(Guid userId, CancellationToken ct = default, bool includeArchived = false)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        await defaultAccounts.EnsureAsync(userId, teamId, ct);
        var accounts = await accountRepository.GetByTeamAsync(teamId, ct, includeArchived);
        return Result<List<Account>>.Ok(accounts);
    }

    public async Task<Result<Account>> CreateAsync(
        Guid userId, string name, string currencyCode, decimal balance, AccountScope scope, CancellationToken ct = default, bool includeInTotal = true)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var currency = await currencyRepository.GetAsync(currencyCode, ct);
        if (currency is null)
            return Result<Account>.NotFound($"Currency '{currencyCode}' not found.");

        Account account;
        try
        {
            account = Account.Create(
                creatorId: new UserId(userId),
                teamId: new TeamId(teamId),
                name: name,
                currencyCode: currency.Code,
                balance: balance,
                scope: scope,
                ownerUserId: scope == AccountScope.Personal ? new UserId(userId) : null);
        }
        catch (Exception ex)
        {
            return Result<Account>.Fail(ex.Message, ErrorType.Validation);
        }

        account.SetIncludeInTotal(includeInTotal);
        var created = await accountRepository.CreateAsync(account, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result<Account>.Ok(created);
    }

    public async Task<Result<Account>> UpdateAsync(
        Guid userId, Guid accountId, string? name, string? currencyCode, decimal? balance,
        CancellationToken ct = default, bool? includeInTotal = null, bool? isArchived = null)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var account = await accountRepository.GetAsync(accountId, ct);
        if (account is null) return Result<Account>.NotFound("Account not found.");
        if (account.TeamId.Id != teamId) return Result<Account>.Forbidden("Access denied.");
        if (account.Scope == AccountScope.Personal && account.OwnerUserId?.Id != userId)
            return Result<Account>.Forbidden("Only the account owner can modify this personal account.");
        if (currencyCode is not null && currencyCode.Trim().ToUpperInvariant() != account.CurrencyCode)
            return Result<Account>.Conflict("Account currency cannot be changed after creation. Create a new account instead.");
        if (balance.HasValue && balance.Value != account.Balance)
            return Result<Account>.Conflict("Direct balance changes are not supported. A balance adjustment operation is required.");
        if ((name is not null || isArchived.HasValue) && await savingsGoalRepository.IsLinkedAccountAsync(accountId, ct))
            return Result<Account>.Conflict("Manage this account through its savings goal.");
        try
        {
            account.Update(name, null);
            if (includeInTotal.HasValue) account.SetIncludeInTotal(includeInTotal.Value);
            if (isArchived.HasValue) account.SetArchived(isArchived.Value);
        }
        catch (ArgumentException ex) { return Result<Account>.Fail(ex.Message, ErrorType.Validation); }
        catch (InvalidOperationException ex) { return Result<Account>.Conflict(ex.Message); }
        return await unitOfWork.ExecuteAsync(async token =>
        {
            var updated = await accountRepository.UpdateAsync(account, name is not null, includeInTotal.HasValue, isArchived.HasValue, token);
            return updated is null
                ? Result<Account>.Conflict("The account is in use or no longer has a zero balance. Change default/budget bindings before archiving.")
                : Result<Account>.Ok(updated);
        }, ct);
    }

    public async Task<Result<Account>> GetDefaultAsync(Guid userId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        return Result<Account>.Ok(await defaultAccounts.EnsureAsync(userId, teamId, ct));
    }

    public async Task<Result<Account>> SetDefaultAsync(Guid userId, Guid accountId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            var result = await defaultAccounts.SetAsync(userId, teamId, accountId, token);
            if (result.IsSuccess && await financeBalances.GetAsync(teamId, token) is not null)
                await financeAccounts.EnsureAsync(teamId, token);
            return result;
        }, ct);
    }

    public async Task<Result> DeleteAsync(Guid userId, Guid accountId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var account = await accountRepository.GetAsync(accountId, ct);
        if (account is null)
            return Result.NotFound("Account not found.");

        if (account.TeamId.Id != teamId)
            return Result.Forbidden("Access denied.");

        if (account.Scope == AccountScope.Personal && account.OwnerUserId?.Id != userId)
            return Result.Forbidden("Only the account owner can modify this personal account.");

        if (await savingsGoalRepository.IsLinkedAccountAsync(accountId, ct))
            return Result.Conflict("A savings goal account cannot be deleted.");

        if (await teamRepository.GetFinanceAccountIdAsync(teamId, ct) == accountId)
            return Result.Conflict("The dedicated finance account cannot be deleted.");

        if (await shoppingListRepository.IsLinkedAccountAsync(accountId, ct))
            return Result.Conflict("An account used by shopping lists cannot be deleted.");

        if (await accountTransactionRepository.HasTransactionsAsync(accountId, ct))
            return Result.Conflict("An account with transactions cannot be deleted.");

        return await unitOfWork.ExecuteAsync(async token =>
            await accountRepository.DeleteAsync(accountId, token)
                ? Result.Ok()
                : Result.Conflict("The account has history or is still used as a default, budget or payment source."), ct);
    }

    public async Task<Result<AccountsTotal>> GetTotalAsync(Guid userId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        await defaultAccounts.EnsureAsync(userId, teamId, ct);
        var accounts = await accountRepository.GetByTeamAsync(teamId, ct, includeArchived: true);

        var currencies = (await currencyRepository.GetAllAsync(ct))
            .ToDictionary(c => c.Code, c => c, StringComparer.OrdinalIgnoreCase);

        var items = new List<AccountTotalItem>(accounts.Count);
        decimal total = 0m;

        foreach (var account in accounts)
        {
            currencies.TryGetValue(account.CurrencyCode, out var currency);
            var converted = currency?.ConvertToRub(account.Balance);

            if (account.IncludeInTotal && !account.IsArchived && converted.HasValue)
                total += converted.Value;

            items.Add(new AccountTotalItem(account, converted, currency));
        }

        return Result<AccountsTotal>.Ok(new AccountsTotal(total, items));
    }

    public Task<Result<List<AccountTransaction>>> GetTransactionsAsync(Guid userId, Guid? accountId, bool withoutAccount, CancellationToken ct = default)
        => QueryTransactionsAsync(userId, new(AccountId: accountId, WithoutAccount: withoutAccount), ct);

    private async Task<Result<Guid>> ValidateQueryAsync(Guid userId, TransactionFilter filter, CancellationToken ct)
    {
        if (filter.Validate() is { } error) return Result<Guid>.Fail(error, ErrorType.Validation);
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        if (filter.AccountId.HasValue)
        {
            var account = await accountRepository.GetAsync(filter.AccountId.Value, ct);
            if (account is null) return Result<Guid>.NotFound("Account not found.");
            if (account.TeamId.Id != teamId) return Result<Guid>.Forbidden("Access denied.");
        }
        return Result<Guid>.Ok(teamId);
    }

    public async Task<Result<List<AccountTransaction>>> QueryTransactionsAsync(Guid userId, TransactionFilter filter, CancellationToken ct = default)
    {
        var team = await ValidateQueryAsync(userId, filter, ct);
        if (!team.IsSuccess) return Result<List<AccountTransaction>>.Fail(team.Error!.Message, team.Error.Type);
        return Result<List<AccountTransaction>>.Ok(await accountTransactionRepository.QueryAsync(team.Value, filter, ct));
    }

    public async Task<Result<PagedResult<AccountTransaction>>> GetTransactionPageAsync(Guid userId, TransactionFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        if (page < 1 || pageSize is < 1 or > 200 || (long)(page - 1) * pageSize > int.MaxValue)
            return Result<PagedResult<AccountTransaction>>.Fail("page must be positive; pageSize must be between 1 and 200.", ErrorType.Validation);
        var team = await ValidateQueryAsync(userId, filter, ct);
        if (!team.IsSuccess) return Result<PagedResult<AccountTransaction>>.Fail(team.Error!.Message, team.Error.Type);
        return Result<PagedResult<AccountTransaction>>.Ok(await accountTransactionRepository.GetPageAsync(team.Value, filter, page, pageSize, ct));
    }

    public async Task<Result<TransactionAnalytics>> GetAnalyticsAsync(Guid userId, TransactionFilter filter, CancellationToken ct = default)
    {
        var team = await ValidateQueryAsync(userId, filter, ct);
        if (!team.IsSuccess) return Result<TransactionAnalytics>.Fail(team.Error!.Message, team.Error.Type);
        return Result<TransactionAnalytics>.Ok(await accountTransactionRepository.GetAnalyticsAsync(team.Value, filter, ct));
    }

    public async Task<Result<AccountTransaction>> CreateTransactionAsync(
        Guid userId, Guid? accountId, Guid? categoryId,
        string title, decimal amount, DateOnly? occurredOn, string? currencyCode,
        CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        Account? account = null;
        if (accountId.HasValue)
        {
            account = await accountRepository.GetAsync(accountId.Value, ct);
            if (account is null)
                return Result<AccountTransaction>.NotFound("Account not found.");
            if (account.TeamId.Id != teamId)
                return Result<AccountTransaction>.Forbidden("Access denied.");
            if (account.Scope == AccountScope.Personal && account.OwnerUserId?.Id != userId)
                return Result<AccountTransaction>.Forbidden("Only the account owner can modify this personal account.");
            if (currencyCode is not null && !string.Equals(currencyCode.Trim(), account.CurrencyCode, StringComparison.OrdinalIgnoreCase))
                return Result<AccountTransaction>.Fail("Currency must match the account currency.", ErrorType.Validation);
            currencyCode = account.CurrencyCode;
        }
        else if (string.IsNullOrWhiteSpace(currencyCode))
        {
            return Result<AccountTransaction>.Fail("Currency is required for a transaction without an account.", ErrorType.Validation);
        }

        if (account?.IsArchived == true)
            return Result<AccountTransaction>.Conflict("Restore the archived account before changing its operations.");

        if (account is not null && await savingsGoalRepository.IsLinkedAccountAsync(account.Id.Id, ct))
            return Result<AccountTransaction>.Conflict("Manage this account through its savings goal.");

        if (await HasInvalidFinancePrecisionAsync(account, amount, ct))
            return Result<AccountTransaction>.Fail("The finance account requires whole kopecks.", ErrorType.Validation);

        FinanceCategoryId? finCategoryId = null;
        if (categoryId.HasValue)
        {
            var category = await categoryRepository.GetAsync(categoryId.Value, ct);
            if (category is null || category.TeamId.Id != teamId)
                return Result<AccountTransaction>.NotFound("Category not found.");
            finCategoryId = category.Id;
        }

        var currency = await currencyRepository.GetAsync(currencyCode!.Trim().ToUpperInvariant(), ct);
        if (currency is null)
            return Result<AccountTransaction>.NotFound("Currency not found.");

        var operationDate = occurredOn ?? DateOnly.FromDateTime(DateTime.UtcNow);

        AccountTransaction transaction;
        try
        {
            transaction = AccountTransaction.Create(
                accountId: account?.Id,
                creatorId: new UserId(userId),
                teamId: new TeamId(teamId),
                categoryId: finCategoryId,
                title: title,
                amount: amount,
                occurredOn: operationDate,
                currency: currency);
        }
        catch (Exception ex)
        {
            return Result<AccountTransaction>.Fail(ex.Message, ErrorType.Validation);
        }

        return await PersistTransactionAsync(transaction, ct);
    }

    public async Task<Result<AccountTransaction>> CreateAdjustmentAsync(
        Guid userId, Guid accountId, string title, decimal amount, DateOnly? occurredOn,
        CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var account = await accountRepository.GetAsync(accountId, ct);
        if (account is null)
            return Result<AccountTransaction>.NotFound("Account not found.");
        if (account.TeamId.Id != teamId)
            return Result<AccountTransaction>.Forbidden("Access denied.");
        if (account.Scope == AccountScope.Personal && account.OwnerUserId?.Id != userId)
            return Result<AccountTransaction>.Forbidden("Only the account owner can modify this personal account.");

        if (account.IsArchived) return Result<AccountTransaction>.Conflict("Restore the archived account before changing its operations.");

        if (await savingsGoalRepository.IsLinkedAccountAsync(accountId, ct))
            return Result<AccountTransaction>.Conflict("Manage this account through its savings goal.");

        if (await HasInvalidFinancePrecisionAsync(account, amount, ct))
            return Result<AccountTransaction>.Fail("The finance account requires whole kopecks.", ErrorType.Validation);

        var currency = await currencyRepository.GetAsync(account.CurrencyCode, ct);
        if (currency is null)
            return Result<AccountTransaction>.NotFound("Currency not found.");

        AccountTransaction transaction;
        try
        {
            transaction = AccountTransaction.CreateAdjustment(
                account.Id, new UserId(userId), account.TeamId, title, amount,
                occurredOn ?? DateOnly.FromDateTime(DateTime.UtcNow), currency);
        }
        catch (ArgumentException ex)
        {
            return Result<AccountTransaction>.Fail(ex.Message, ErrorType.Validation);
        }
        catch (OverflowException)
        {
            return Result<AccountTransaction>.Fail("The amount or its RUB equivalent is too large.", ErrorType.Validation);
        }

        return await PersistTransactionAsync(transaction, ct);
    }

    public async Task<Result<AccountTransfer>> CreateTransferAsync(
        Guid userId, Guid fromAccountId, Guid toAccountId, string title,
        decimal fromAmount, decimal toAmount, DateOnly? occurredOn, CancellationToken ct = default)
    {
        if (fromAccountId == toAccountId)
            return Result<AccountTransfer>.Fail("Source and destination accounts must be different.", ErrorType.Validation);

        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var from = await accountRepository.GetAsync(fromAccountId, ct);
        var to = await accountRepository.GetAsync(toAccountId, ct);
        if (from is null || to is null)
            return Result<AccountTransfer>.NotFound("Account not found.");
        if (from.TeamId.Id != teamId || to.TeamId.Id != teamId)
            return Result<AccountTransfer>.Forbidden("Access denied.");
        if (from.Scope == AccountScope.Personal && from.OwnerUserId?.Id != userId
            || to.Scope == AccountScope.Personal && to.OwnerUserId?.Id != userId)
            return Result<AccountTransfer>.Forbidden("Only the account owner can modify this personal account.");

        if (from.IsArchived || to.IsArchived)
            return Result<AccountTransfer>.Conflict("Restore archived accounts before transferring funds.");

        if (await savingsGoalRepository.IsLinkedAccountAsync(fromAccountId, ct)
            || await savingsGoalRepository.IsLinkedAccountAsync(toAccountId, ct))
            return Result<AccountTransfer>.Conflict("Use the savings goal endpoints to move these funds.");

        if (await HasInvalidFinancePrecisionAsync(from, fromAmount, ct)
            || await HasInvalidFinancePrecisionAsync(to, toAmount, ct))
            return Result<AccountTransfer>.Fail("The finance account requires whole kopecks.", ErrorType.Validation);

        var fromCurrency = await currencyRepository.GetAsync(from.CurrencyCode, ct);
        var toCurrency = from.CurrencyCode == to.CurrencyCode
            ? fromCurrency : await currencyRepository.GetAsync(to.CurrencyCode, ct);
        if (fromCurrency is null || toCurrency is null)
            return Result<AccountTransfer>.NotFound("Currency not found.");

        AccountTransfer transfer;
        try
        {
            transfer = AccountTransfer.Create(from, to, new UserId(userId), title,
                fromAmount, toAmount, occurredOn ?? DateOnly.FromDateTime(DateTime.UtcNow),
                fromCurrency, toCurrency);
        }
        catch (ArgumentException ex)
        {
            return Result<AccountTransfer>.Fail(ex.Message, ErrorType.Validation);
        }
        catch (OverflowException)
        {
            return Result<AccountTransfer>.Fail("The amount or its RUB equivalent is too large.", ErrorType.Validation);
        }

        return await unitOfWork.ExecuteAsync(async token =>
        {
            await accountTransactionRepository.CreateAsync(transfer.Outgoing, token);
            await accountTransactionRepository.CreateAsync(transfer.Incoming, token);

            // Consistent row update order avoids deadlocks for opposite transfers.
            foreach (var leg in new[] { transfer.Outgoing, transfer.Incoming }.OrderBy(t => t.AccountId!.Id))
            {
                var updated = await accountRepository.AdjustBalanceAsync(leg.AccountId!.Id, leg.Amount, token);
                if (updated is null)
                    return Result<AccountTransfer>.Conflict("The account is missing or archived.");
            }

            return Result<AccountTransfer>.Ok(transfer);
        }, ct);
    }

    private async Task<bool> HasInvalidFinancePrecisionAsync(Account? account, decimal amount, CancellationToken ct)
        => account is not null && decimal.Round(amount, 2) != amount
            && await accountRepository.RequiresWholeKopecksAsync(account.Id.Id, ct);

    private Task<Result<AccountTransaction>> PersistTransactionAsync(AccountTransaction transaction, CancellationToken ct)
        => unitOfWork.ExecuteAsync(async token =>
        {
            var created = await accountTransactionRepository.CreateAsync(transaction, token);
            if (transaction.AccountId is not null)
            {
                var updatedAccount = await accountRepository.AdjustBalanceAsync(
                    transaction.AccountId.Id, transaction.Amount, token);
                if (updatedAccount is null)
                    return Result<AccountTransaction>.Conflict("The account is missing or archived.");
                if (updatedAccount.Scope == AccountScope.Shared
                    && transaction.Kind is AccountTransactionKind.Expense or AccountTransactionKind.Income)
                {
                    await notifications.SendToTeamAsync(transaction.TeamId.Id, NotificationType.Finance,
                        "Операция с общего счёта",
                        $"{transaction.Title}: {transaction.Amount:0.########} {transaction.CurrencyCode}, счёт «{updatedAccount.Name}».",
                        excludeUserId: transaction.CreatorId.Id, pushOverHub: true, ct: token);
                }
            }

            return Result<AccountTransaction>.Ok(created);
        }, ct);

    private async Task<Result<Account?>> ReadEditableSourceAsync(
        Guid userId, Guid teamId, Guid creatorId, Guid? accountId, string currencyCode, CancellationToken ct)
    {
        if (!accountId.HasValue)
            return creatorId == userId ? Result<Account?>.Ok(null)
                : Result<Account?>.Forbidden("Only the author can modify or select a transaction without an account.");
        var account = await accountRepository.GetAsync(accountId.Value, ct);
        if (account is null) return Result<Account?>.NotFound("Account not found.");
        if (account.TeamId.Id != teamId) return Result<Account?>.Forbidden("Access denied.");
        if (account.Scope == AccountScope.Personal && account.OwnerUserId?.Id != userId)
            return Result<Account?>.Forbidden("Only the account owner can modify this personal account.");
        if (account.IsArchived)
            return Result<Account?>.Conflict("Restore the archived account before changing its operations.");
        if (account.CurrencyCode != currencyCode)
            return Result<Account?>.Conflict("The source must use the transaction's currency. Currency exchange requires a separate workflow.");
        if (await savingsGoalRepository.IsLinkedAccountAsync(account.Id.Id, ct))
            return Result<Account?>.Conflict("Manage this account through its savings goal.");
        return Result<Account?>.Ok(account);
    }

    public async Task<Result<AccountTransaction>> UpdateTransactionAsync(
        Guid userId, Guid transactionId,
        Guid? categoryId, string? title, decimal? amount, DateOnly? occurredOn,
        CancellationToken ct = default, long? expectedVersion = null,
        TransactionSourceChange? sourceChange = null, bool updateCategory = true)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var transaction = await accountTransactionRepository.GetAsync(transactionId, ct);
        if (transaction is null) return Result<AccountTransaction>.NotFound("Account transaction not found.");
        if (transaction.TeamId.Id != teamId) return Result<AccountTransaction>.Forbidden("Access denied.");
        var oldSource = await ReadEditableSourceAsync(userId, teamId, transaction.CreatorId.Id,
            transaction.AccountId?.Id, transaction.CurrencyCode, ct);
        if (!oldSource.IsSuccess) return Result<AccountTransaction>.Fail(oldSource.Error!.Message, oldSource.Error.Type);
        if (transaction.Kind is not (AccountTransactionKind.Expense or AccountTransactionKind.Income))
            return Result<AccountTransaction>.Conflict("This operation requires a dedicated modification workflow.");
        if (expectedVersion.HasValue && (expectedVersion <= 0 || transaction.Version != expectedVersion))
            return Result<AccountTransaction>.Conflict("The transaction has changed. Reload it before editing.");
        var newSource = oldSource;
        if (sourceChange is not null && sourceChange.AccountId != transaction.AccountId?.Id)
            newSource = await ReadEditableSourceAsync(userId, teamId, transaction.CreatorId.Id,
                sourceChange.AccountId, transaction.CurrencyCode, ct);
        if (!newSource.IsSuccess) return Result<AccountTransaction>.Fail(newSource.Error!.Message, newSource.Error.Type);
        if (await HasInvalidFinancePrecisionAsync(newSource.Value, amount ?? transaction.Amount, ct))
            return Result<AccountTransaction>.Fail("The finance account requires whole kopecks.", ErrorType.Validation);

        FinanceCategoryId? finCategoryId = null;
        if (updateCategory && categoryId.HasValue)
        {
            var category = await categoryRepository.GetAsync(categoryId.Value, ct);
            if (category is null || category.TeamId.Id != teamId)
                return Result<AccountTransaction>.NotFound("Category not found.");
            finCategoryId = category.Id;
        }
        var oldAmount = transaction.Amount;
        var oldAccountId = transaction.AccountId?.Id;
        try
        {
            if (updateCategory) transaction.SetCategoryId(finCategoryId);
            if (title is not null) transaction.SetTitle(title);
            if (amount.HasValue) transaction.SetAmount(amount.Value);
            if (occurredOn.HasValue) transaction.SetOccurredOn(occurredOn.Value);
            if (sourceChange is not null) transaction.ChangeSource(newSource.Value);
        }
        catch (ArgumentException ex) { return Result<AccountTransaction>.Fail(ex.Message, ErrorType.Validation); }
        catch (InvalidOperationException ex) { return Result<AccountTransaction>.Conflict(ex.Message); }
        catch (OverflowException) { return Result<AccountTransaction>.Fail("The amount or its RUB equivalent is too large.", ErrorType.Validation); }

        return await unitOfWork.ExecuteAsync(async token =>
        {
            var updated = await accountTransactionRepository.UpdateAsync(transaction, token);
            if (updated is null)
                return Result<AccountTransaction>.Conflict("The transaction changed or its source is unavailable. Reload it before editing.");
            var deltas = new Dictionary<Guid, decimal>();
            if (oldAccountId.HasValue) deltas[oldAccountId.Value] = -oldAmount;
            if (transaction.AccountId is not null)
            {
                var id = transaction.AccountId.Id;
                deltas[id] = deltas.GetValueOrDefault(id) + transaction.Amount;
            }
            // All multi-account workflows acquire balance locks in the same order.
            // Keep zero deltas too: they protect metadata-only changes against concurrent archiving.
            foreach (var (id, delta) in deltas.OrderBy(x => x.Key))
                if (await accountRepository.AdjustBalanceAsync(id, delta, token) is null)
                    return Result<AccountTransaction>.Conflict("A source account is missing or archived. No changes were saved.");
            return Result<AccountTransaction>.Ok(updated);
        }, ct);
    }

    public async Task<Result> DeleteTransactionAsync(Guid userId, Guid transactionId, CancellationToken ct = default, long? expectedVersion = null)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var transaction = await accountTransactionRepository.GetAsync(transactionId, ct);
        if (transaction is null)
            return Result.NotFound("Account transaction not found.");
        if (transaction.TeamId.Id != teamId)
            return Result.Forbidden("Access denied.");

        Account? account = null;
        if (transaction.AccountId is not null)
        {
            account = await accountRepository.GetAsync(transaction.AccountId.Id, ct);
            if (account is null)
                return Result.NotFound("Account not found.");
            if (account.TeamId.Id != teamId)
                return Result.Forbidden("Access denied.");
            if (account.Scope == AccountScope.Personal && account.OwnerUserId?.Id != userId)
                return Result.Forbidden("Only the account owner can modify this personal account.");
        }
        else if (transaction.CreatorId.Id != userId)
        {
            return Result.Forbidden("Only the author can modify a transaction without an account.");
        }

        if (account?.IsArchived == true)
            return Result.Conflict("Restore the archived account before changing its operations.");

        if (account is not null && await savingsGoalRepository.IsLinkedAccountAsync(account.Id.Id, ct))
            return Result.Conflict("Manage this account through its savings goal.");

        if (transaction.Kind is not (AccountTransactionKind.Expense or AccountTransactionKind.Income))
            return Result.Conflict("This operation requires a dedicated deletion workflow.");

        if (expectedVersion.HasValue && (expectedVersion <= 0 || transaction.Version != expectedVersion))
            return Result.Conflict("The transaction has changed. Reload it before deleting.");

        return await unitOfWork.ExecuteAsync(async token =>
        {
            if (!await accountTransactionRepository.DeleteAsync(transactionId, transaction.Version, token))
                return Result.Conflict("The transaction has changed or was deleted. Reload it before deleting.");

            if (account is not null)
            {
                var updatedAccount = await accountRepository.AdjustBalanceAsync(
                    account.Id.Id, -transaction.Amount, token);
                if (updatedAccount is null)
                    return Result.Conflict("The account is missing or archived.");
            }

            return Result.Ok();
        }, ct);
    }
}
