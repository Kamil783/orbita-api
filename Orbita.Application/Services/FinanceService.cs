using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Application.Helpers;
using Orbita.Application.Models;
using Orbita.Domain.Entities;
using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Application.Services;

public class FinanceService(
    IFinanceBalanceRepository balanceRepository,
    IFinanceCategoryRepository categoryRepository,
    ISavingsGoalRepository savingsGoalRepository,
    ISavingsGoalFundsService savingsGoalFundsService,
    ISpendingLimitRepository spendingLimitRepository,
    IShoppingListRepository shoppingListRepository,
    IShoppingListPaymentService shoppingListPaymentService,
    IAccountRepository accountRepository,
    IAccountTransactionRepository accountTransactionRepository,
    IAccountService accountService,
    IFinanceAccountProvider financeAccounts,
    IRecurringPaymentRepository recurringPaymentRepository,
    IPlannedPurchaseRepository plannedPurchaseRepository,
    ITeamRepository teamRepository,
    ITeamProvider teamProvider,
    IUnitOfWork unitOfWork) : IFinanceService
{
    public async Task<Result<FinanceBalance>> GetBalanceAsync(Guid userId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var balance = await balanceRepository.EnsureAsync(teamId, ct);

        return Result<FinanceBalance>.Ok(balance);
    }

    public async Task<Result<FinanceBalance>> AdjustBalanceAsync(Guid userId, long amount, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var account = await financeAccounts.EnsureAsync(teamId, ct);
        var adjusted = await accountService.CreateAdjustmentAsync(userId, account.Id.Id,
            "Корректировка общего баланса", amount / 100m, null, ct);
        if (!adjusted.IsSuccess)
            return Result<FinanceBalance>.Fail(adjusted.Error!.Message, adjusted.Error.Type);
        return Result<FinanceBalance>.Ok(await balanceRepository.EnsureAsync(teamId, ct));
    }

    public async Task<Result<List<FinanceCategory>>> GetCategoriesAsync(Guid userId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var categories = await categoryRepository.GetByTeamAsync(teamId, ct);
        return Result<List<FinanceCategory>>.Ok(categories);
    }

    public async Task<Result<FinanceCategory>> CreateCategoryAsync(
        Guid userId, string name, string icon, string bg, string color,
        long? weeklyLimit, long? monthlyLimit, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var category = FinanceCategory.Create(
            creatorId: new UserId(userId),
            teamId: new TeamId(teamId),
            name: name,
            icon: icon,
            bg: bg,
            color: color,
            weeklyLimit: weeklyLimit,
            monthlyLimit: monthlyLimit);

        var created = await categoryRepository.CreateAsync(category, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result<FinanceCategory>.Ok(created);
    }

    public async Task<Result<FinanceCategory>> UpdateCategoryAsync(
        Guid userId, Guid categoryId, string? name, string? icon, string? bg, string? color,
        long? weeklyLimit, long? monthlyLimit, CancellationToken ct = default)
    {

        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var category = await categoryRepository.GetAsync(categoryId, ct);
        if (category is null)
            return Result<FinanceCategory>.NotFound("Category not found.");

        if (category.TeamId.Id != teamId)
            return Result<FinanceCategory>.Forbidden("Access denied.");

        if (name is not null)
            category.SetName(name);

        if (icon is not null)
            category.SetIcon(icon);

        if (bg is not null)
            category.SetBg(bg);

        if (color is not null)
            category.SetColor(color);

        if (weeklyLimit.HasValue || monthlyLimit.HasValue)
        {
            category.SetLimits(
                weeklyLimit ?? category.WeeklyLimit,
                monthlyLimit ?? category.MonthlyLimit);
        }

        var updated = await categoryRepository.UpdateAsync(category, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result<FinanceCategory>.Ok(updated);
    }

    public async Task<Result<List<SavingsGoal>>> GetSavingsGoalsAsync(Guid userId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var goals = await savingsGoalRepository.GetByTeamAsync(teamId, ct);
        return Result<List<SavingsGoal>>.Ok(goals);
    }

    public async Task<Result<SavingsGoal>> CreateSavingsGoalAsync(Guid userId, string name, long target, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var goal = SavingsGoal.Create(
            creatorId: new UserId(userId),
            teamId: new TeamId(teamId),
            name: name,
            target: target);

        var source = await financeAccounts.EnsureAsync(teamId, ct);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            var accountName = $"Накопления: {name}";
            var account = Account.Create(new UserId(userId), new TeamId(teamId),
                accountName[..Math.Min(accountName.Length, 100)], "RUB", 0m, source.Scope,
                source.Scope == AccountScope.Personal ? new UserId(userId) : null);
            await accountRepository.CreateAsync(account, token);
            goal.LinkAccount(account);
            var created = await savingsGoalRepository.CreateAsync(goal, token);
            return Result<SavingsGoal>.Ok(created);
        }, ct);
    }

    public async Task<Result<SavingsGoal>> UpdateSavingsGoalDetailsAsync(Guid userId, Guid goalId, string? name, long? target, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var goal = await savingsGoalRepository.GetAsync(goalId, ct);
        if (goal is null)
            return Result<SavingsGoal>.NotFound("Savings goal not found.");

        if (goal.TeamId.Id != teamId)
            return Result<SavingsGoal>.Forbidden("Access denied.");

        if (goal.AccountId is not null)
        {
            var account = await accountRepository.GetAsync(goal.AccountId.Id, ct);
            if (account?.Scope == AccountScope.Personal && account.OwnerUserId?.Id != userId)
                return Result<SavingsGoal>.Forbidden("Only the owner can modify this personal savings goal.");
        }

        try
        {
            goal.UpdateDetails(name, target);
        }
        catch (Exception ex)
        {
            return Result<SavingsGoal>.Fail(ex.Message, ErrorType.Validation);
        }

        var updated = await savingsGoalRepository.UpdateDetailsAsync(goalId, goal.Name, goal.Target, ct);
        if (updated is null)
            return Result<SavingsGoal>.Conflict("Target cannot be less than current saved amount.");

        return Result<SavingsGoal>.Ok(updated);
    }

    public async Task<Result<SavingsGoal>> TopUpSavingsGoalAsync(Guid userId, Guid goalId, long amount, CancellationToken ct = default)
        => await MoveSavingsGoalFundsAsync(userId, goalId, amount, isTopUp: true, ct);

    public async Task<Result<SavingsGoal>> WithdrawFromSavingsGoalAsync(Guid userId, Guid goalId, long amount, CancellationToken ct = default)
        => await MoveSavingsGoalFundsAsync(userId, goalId, amount, isTopUp: false, ct);

    /// <summary>
    /// Перекладывает деньги между общим балансом и целью накопления. Обе суммы меняются
    /// атомарными UPDATE в одной транзакции, поэтому параллельные операции не затирают
    /// друг друга и не могут развести баланс с накоплениями.
    /// </summary>
    private async Task<Result<SavingsGoal>> MoveSavingsGoalFundsAsync(
        Guid userId, Guid goalId, long amount, bool isTopUp, CancellationToken ct)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var goal = await savingsGoalRepository.GetAsync(goalId, ct);
        if (goal is null) return Result<SavingsGoal>.NotFound("Savings goal not found.");
        if (goal.TeamId.Id != teamId) return Result<SavingsGoal>.Forbidden("Access denied.");
        if (goal.AccountId is null) return Result<SavingsGoal>.Conflict("The savings goal must be migrated first.");
        return await savingsGoalFundsService.MoveAsync(userId, goal, amount, isTopUp, ct);
    }

    public async Task<Result> DeleteSavingsGoalAsync(Guid userId, Guid goalId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        return await unitOfWork.ExecuteAsync(async token =>
        {
            var goal = await savingsGoalRepository.GetForUpdateAsync(goalId, token);
            if (goal is null) return Result.NotFound("Savings goal not found.");
            if (goal.TeamId.Id != teamId) return Result.Forbidden("Access denied.");

            Account? account = null;
            if (goal.AccountId is not null)
            {
                account = await accountRepository.GetAsync(goal.AccountId.Id, token);
                if (account is null || account.TeamId.Id != teamId)
                    return Result.Conflict("The savings account is missing. Reload the page.");
                if (account.Scope == AccountScope.Personal && account.OwnerUserId?.Id != userId)
                    return Result.Forbidden("Only the owner can close this personal savings goal.");
            }
            if (goal.Current != 0 || account?.Balance is not (null or 0m))
                return Result.Conflict("Withdraw all saved funds before closing the goal.");
            if (!await savingsGoalRepository.DeleteAsync(goalId, token))
                return Result.Conflict("The savings goal changed. Reload the page and try again.");

            if (account is not null)
            {
                if (await accountTransactionRepository.HasTransactionsAsync(account.Id.Id, token))
                {
                    // Keep the complete transfer history, but remove the account from active lists.
                    account.SetArchived(true);
                    if (await accountRepository.UpdateAsync(account, false, false, true, token) is null)
                        return Result.Conflict("The savings account is still in use and cannot be closed.");
                }
                else if (!await accountRepository.DeleteAsync(account.Id.Id, token))
                    return Result.Conflict("The savings account changed or is still in use. Reload the page and try again.");
            }
            return Result.Ok();
        }, ct);
    }

    public async Task<Result<SpendingLimit>> GetSpendingLimitsAsync(Guid userId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var limit = await spendingLimitRepository.GetAsync(teamId, ct);
        if (limit is null)
        {
            limit = SpendingLimit.Create(new TeamId(teamId));
            limit = await spendingLimitRepository.CreateAsync(limit, ct);
            await unitOfWork.SaveChangesAsync(ct);
        }

        return Result<SpendingLimit>.Ok(limit);
    }

    public async Task<Result<SpendingLimit>> UpdateSpendingLimitsAsync(
        Guid userId, long monthlyLimit, long weeklyLimit, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        // UpdateAsync сам создаёт строку, если её нет — отдельный CreateAsync здесь дал бы
        // вторую Added-сущность с тем же ключом.
        var limit = await spendingLimitRepository.GetAsync(teamId, ct)
                    ?? SpendingLimit.Create(new TeamId(teamId));

        limit.Update(monthlyLimit, weeklyLimit);
        var updated = await spendingLimitRepository.UpdateAsync(limit, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result<SpendingLimit>.Ok(updated);
    }

    public async Task<Result<List<ShoppingList>>> GetShoppingListsAsync(Guid userId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var lists = await shoppingListRepository.GetByTeamAsync(teamId, ct);
        return Result<List<ShoppingList>>.Ok(lists);
    }

    private async Task<Result<Account?>> ReadShoppingAccountAsync(Guid userId, Guid teamId, Guid? accountId, CancellationToken ct)
    {
        if (accountId is null) return Result<Account?>.Ok(null);
        var account = await accountRepository.GetAsync(accountId.Value, ct);
        if (account is null) return Result<Account?>.NotFound("Account not found.");
        if (account.TeamId.Id != teamId) return Result<Account?>.Forbidden("Access denied.");
        if (account.Scope == AccountScope.Personal && account.OwnerUserId?.Id != userId)
            return Result<Account?>.Forbidden("Only the account owner can select this personal account for purchases.");
        if (account.IsArchived) return Result<Account?>.Conflict("Restore the archived account before selecting it for purchases.");
        if (account.CurrencyCode != "RUB")
            return Result<Account?>.Fail("Shopping list prices use RUB. Select a RUB account.", ErrorType.Validation);
        if (await savingsGoalRepository.IsLinkedAccountAsync(account.Id.Id, ct))
            return Result<Account?>.Conflict("A savings goal account cannot be used for shopping payments.");
        return Result<Account?>.Ok(account);
    }

    public async Task<Result<ShoppingList>> CreateShoppingListAsync(Guid userId, string name, Guid? accountId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var source = await ReadShoppingAccountAsync(userId, teamId, accountId, ct);
        if (!source.IsSuccess) return Result<ShoppingList>.Fail(source.Error!.Message, source.Error.Type);
        ShoppingList list;
        try { list = ShoppingList.Create(new UserId(userId), new TeamId(teamId), name, source.Value); }
        catch (ArgumentException ex) { return Result<ShoppingList>.Fail(ex.Message, ErrorType.Validation); }
        var created = await shoppingListRepository.CreateAsync(list, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return Result<ShoppingList>.Ok(created);
    }

    public async Task<Result<ShoppingList>> UpdateShoppingListAsync(Guid userId, Guid listId, string? name, bool? pinned,
        Guid? accountId, CancellationToken ct = default, bool updateAccount = false)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var list = await shoppingListRepository.GetAsync(listId, ct);
        if (list is null) return Result<ShoppingList>.NotFound("Shopping list not found.");
        if (list.TeamId.Id != teamId) return Result<ShoppingList>.Forbidden("Access denied.");
        Account? source = null;
        var changeSource = updateAccount && list.AccountId?.Id != accountId;
        if (changeSource)
        {
            var result = await ReadShoppingAccountAsync(userId, teamId, accountId, ct);
            if (!result.IsSuccess) return Result<ShoppingList>.Fail(result.Error!.Message, result.Error.Type);
            source = result.Value;
        }
        try
        {
            if (name is not null) list.SetName(name);
            if (pinned.HasValue) list.SetPinned(pinned.Value);
            if (changeSource) list.SetAccount(source);
        }
        catch (ArgumentException ex) { return Result<ShoppingList>.Fail(ex.Message, ErrorType.Validation); }
        var updated = await shoppingListRepository.UpdateAsync(list, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return Result<ShoppingList>.Ok(updated);
    }

    public async Task<Result> DeleteShoppingListAsync(Guid userId, Guid listId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var list = await shoppingListRepository.GetAsync(listId, ct);
        if (list is null)
            return Result.NotFound("Shopping list not found.");

        if (list.TeamId.Id != teamId)
            return Result.Forbidden("Access denied.");

        await shoppingListRepository.DeleteAsync(listId, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result<ShoppingListItem>> AddShoppingListItemAsync(Guid userId, Guid listId, string name, long? price, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var list = await shoppingListRepository.GetAsync(listId, ct);
        if (list is null)
            return Result<ShoppingListItem>.NotFound("Shopping list not found.");

        if (list.TeamId.Id != teamId)
            return Result<ShoppingListItem>.Forbidden("Access denied.");

        var maxOrder = await shoppingListRepository.GetMaxItemOrderAsync(listId, ct);

        var item = ShoppingListItem.Create(
            listId: new ShoppingListId(listId),
            name: name,
            price: price,
            order: maxOrder + 1);

        var created = await shoppingListRepository.AddItemAsync(item, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result<ShoppingListItem>.Ok(created);
    }

    public async Task<Result> DeleteShoppingListItemAsync(Guid userId, Guid listId, Guid itemId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var list = await shoppingListRepository.GetAsync(listId, ct);
        if (list is null)
            return Result.NotFound("Shopping list not found.");

        if (list.TeamId.Id != teamId)
            return Result.Forbidden("Access denied.");

        var item = await shoppingListRepository.GetItemAsync(itemId, ct);
        if (item is null)
            return Result.NotFound("Shopping list item not found.");

        if (item.ListId.Id != listId)
            return Result.NotFound("Shopping list item not found.");

        await shoppingListRepository.DeleteItemAsync(itemId, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result<ShoppingListItem>> UpdateShoppingListItemAsync(Guid userId, Guid listId, Guid itemId, bool bought, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var list = await shoppingListRepository.GetAsync(listId, ct);
        if (list is null)
            return Result<ShoppingListItem>.NotFound("Shopping list not found.");

        if (list.TeamId.Id != teamId)
            return Result<ShoppingListItem>.Forbidden("Access denied.");

        var item = await shoppingListRepository.GetItemAsync(itemId, ct);
        if (item is null)
            return Result<ShoppingListItem>.NotFound("Shopping list item not found.");

        if (item.ListId.Id != listId)
            return Result<ShoppingListItem>.NotFound("Shopping list item not found.");

        if (item.Bought == bought)
            return Result<ShoppingListItem>.Ok(item);

        return await unitOfWork.ExecuteAsync(async token =>
        {
            item.ChangeBoughtStatus(bought);

            if (bought)
            {
                var sync = await SyncBoughtItemTransactionAsync(userId, item, list, token);
                if (!sync.IsSuccess)
                    return Result<ShoppingListItem>.Fail(sync.Error!.Message, sync.Error.Type);
            }
            else
            {
                var cancelled = await shoppingListPaymentService.CancelAsync(userId, list, item, token);
                if (!cancelled.IsSuccess)
                    return Result<ShoppingListItem>.Fail(cancelled.Error!.Message, cancelled.Error.Type);
            }
            var updated = await shoppingListRepository.UpdateItemAsync(item, token);
            return Result<ShoppingListItem>.Ok(updated);
        }, ct);
    }

    /// <summary>
    /// Держит связанную операцию счёта в согласии с купленной позицией. Баланс правится
    /// только через операцию (её дельту), иначе сумма операции и баланс расходятся.
    /// </summary>
    private Task<Result> SyncBoughtItemTransactionAsync(Guid userId, ShoppingListItem item, ShoppingList list, CancellationToken ct)
        => shoppingListPaymentService.SyncAsync(userId, list, item, ct);

    public async Task<Result> ReorderShoppingListItemsAsync(Guid userId, Guid listId, List<Guid> itemIds, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var list = await shoppingListRepository.GetAsync(listId, ct);
        if (list is null)
            return Result.NotFound("Shopping list not found.");

        if (list.TeamId.Id != teamId)
            return Result.Forbidden("Access denied.");

        var existingIds = list.Items.Select(i => i.Id.Id).ToHashSet();
        var providedIds = itemIds.ToHashSet();

        if (existingIds.Count != itemIds.Count || !existingIds.SetEquals(providedIds))
            return Result.Fail("Item IDs do not match the items in the list.", ErrorType.Validation);

        await shoppingListRepository.ReorderItemsAsync(listId, itemIds, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result<ShoppingListItem>> UpdateShoppingListItemDetailsAsync(Guid userId, Guid listId, Guid itemId, string? name, long? price, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var list = await shoppingListRepository.GetAsync(listId, ct);
        if (list is null)
            return Result<ShoppingListItem>.NotFound("Shopping list not found.");

        if (list.TeamId.Id != teamId)
            return Result<ShoppingListItem>.Forbidden("Access denied.");

        var item = await shoppingListRepository.GetItemAsync(itemId, ct);
        if (item is null)
            return Result<ShoppingListItem>.NotFound("Shopping list item not found.");

        if (item.ListId.Id != listId)
            return Result<ShoppingListItem>.NotFound("Shopping list item not found.");

        return await unitOfWork.ExecuteAsync(async token =>
        {
            try
            {
                item.UpdateDetails(name, price);
            }
            catch (Exception ex)
            {
                return Result<ShoppingListItem>.Fail(ex.Message, ErrorType.Validation);
            }

            if (item.Bought)
            {
                var sync = await SyncBoughtItemTransactionAsync(userId, item, list, token);
                if (!sync.IsSuccess)
                    return Result<ShoppingListItem>.Fail(sync.Error!.Message, sync.Error.Type);
            }

            var updated = await shoppingListRepository.UpdateItemAsync(item, token);
            return Result<ShoppingListItem>.Ok(updated);
        }, ct);
    }

    public async Task<Result<List<RecurringPayment>>> GetRecurringPaymentsAsync(Guid userId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var payments = await recurringPaymentRepository.GetByTeamAsync(teamId, ct);
        return Result<List<RecurringPayment>>.Ok(payments);
    }

    public async Task<Result<RecurringPayment>> CreateRecurringPaymentAsync(
        Guid userId, string title, long amount, int dayOfMonth, Guid? categoryId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        FinanceCategoryId? finCategoryId = null;
        if (categoryId.HasValue)
        {
            var category = await categoryRepository.GetAsync(categoryId.Value, ct);
            if (category is null || category.TeamId.Id != teamId)
                return Result<RecurringPayment>.NotFound("Category not found.");
            finCategoryId = category.Id;
        }

        var payment = RecurringPayment.Create(
            creatorId: new UserId(userId),
            teamId: new TeamId(teamId),
            title: title,
            amount: amount,
            dayOfMonth: dayOfMonth,
            categoryId: finCategoryId);

        var created = await recurringPaymentRepository.CreateAsync(payment, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result<RecurringPayment>.Ok(created);
    }

    public async Task<Result<RecurringPayment>> UpdateRecurringPaymentAsync(
        Guid userId, Guid paymentId, string? title, long? amount, int? dayOfMonth,
        Guid? categoryId, bool clearCategory, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var payment = await recurringPaymentRepository.GetAsync(paymentId, ct);
        if (payment is null)
            return Result<RecurringPayment>.NotFound("Recurring payment not found.");

        if (payment.TeamId.Id != teamId)
            return Result<RecurringPayment>.Forbidden("Access denied.");

        FinanceCategoryId? finCategoryId = null;
        if (!clearCategory && categoryId.HasValue)
        {
            var category = await categoryRepository.GetAsync(categoryId.Value, ct);
            if (category is null || category.TeamId.Id != teamId)
                return Result<RecurringPayment>.NotFound("Category not found.");
            finCategoryId = category.Id;
        }

        payment.Update(title, amount, dayOfMonth, finCategoryId, clearCategory);
        var updated = await recurringPaymentRepository.UpdateAsync(payment, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result<RecurringPayment>.Ok(updated);
    }

    public async Task<Result> DeleteRecurringPaymentAsync(Guid userId, Guid paymentId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var payment = await recurringPaymentRepository.GetAsync(paymentId, ct);
        if (payment is null)
            return Result.NotFound("Recurring payment not found.");

        if (payment.TeamId.Id != teamId)
            return Result.Forbidden("Access denied.");

        await recurringPaymentRepository.DeleteAsync(paymentId, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result<List<PlannedPurchase>>> GetPlannedPurchasesAsync(
        Guid userId,
        DateOnly? from,
        DateOnly? to,
        PlannedPurchaseStatus? status,
        PlannedPurchaseDirection? direction,
        PlannedPurchaseAssigneeKind? assigneeKind,
        Guid? assigneeUserId,
        Guid? categoryId,
        CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var items = await plannedPurchaseRepository.GetByTeamAsync(
            teamId, from, to, status, direction, assigneeKind, assigneeUserId, categoryId, ct);
        return Result<List<PlannedPurchase>>.Ok(items);
    }

    public async Task<Result<PlannedPurchase>> CreatePlannedPurchaseAsync(
        Guid userId,
        string title,
        DateOnly date,
        PlannedPurchaseDirection direction,
        long amount,
        long? actualAmount,
        PlannedPurchaseAssigneeKind? assigneeKind,
        Guid? assigneeUserId,
        Guid? categoryId,
        string? note,
        CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var assigneeResolution = await ResolveAssigneeAsync(teamId, assigneeKind, assigneeUserId, ct);
        if (!assigneeResolution.IsSuccess)
            return Result<PlannedPurchase>.Fail(assigneeResolution.Error!.Message, assigneeResolution.Error.Type);

        FinanceCategoryId? finCategoryId = null;
        if (categoryId.HasValue)
        {
            var category = await categoryRepository.GetAsync(categoryId.Value, ct);
            if (category is null || category.TeamId.Id != teamId)
                return Result<PlannedPurchase>.NotFound("Category not found.");
            finCategoryId = category.Id;
        }

        PlannedPurchase purchase;
        try
        {
            purchase = PlannedPurchase.Create(
                ownerId: new UserId(userId),
                teamId: new TeamId(teamId),
                title: title,
                date: date,
                direction: direction,
                amount: amount,
                actualAmount: actualAmount,
                assigneeKind: assigneeKind,
                assigneeUserId: assigneeResolution.Value,
                categoryId: finCategoryId,
                note: note);
        }
        catch (Exception ex)
        {
            return Result<PlannedPurchase>.Fail(ex.Message, ErrorType.Validation);
        }

        var created = await plannedPurchaseRepository.CreateAsync(purchase, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result<PlannedPurchase>.Ok(created);
    }

    public async Task<Result<PlannedPurchase>> UpdatePlannedPurchaseAsync(
        Guid userId,
        Guid purchaseId,
        string? title,
        DateOnly? date,
        PlannedPurchaseDirection? direction,
        long? amount,
        long? actualAmount,
        PlannedPurchaseAssigneeKind? assigneeKind,
        Guid? assigneeUserId,
        Guid? categoryId,
        string? note,
        PlannedPurchaseStatus? status,
        CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var purchase = await plannedPurchaseRepository.GetAsync(purchaseId, ct);
        if (purchase is null)
            return Result<PlannedPurchase>.NotFound("Planned purchase not found.");

        if (purchase.TeamId.Id != teamId)
            return Result<PlannedPurchase>.Forbidden("Access denied.");

        var assigneeResolution = await ResolveAssigneeAsync(teamId, assigneeKind, assigneeUserId, ct);
        if (!assigneeResolution.IsSuccess)
            return Result<PlannedPurchase>.Fail(assigneeResolution.Error!.Message, assigneeResolution.Error.Type);

        FinanceCategoryId? finCategoryId = null;
        if (categoryId.HasValue)
        {
            var category = await categoryRepository.GetAsync(categoryId.Value, ct);
            if (category is null || category.TeamId.Id != teamId)
                return Result<PlannedPurchase>.NotFound("Category not found.");
            finCategoryId = category.Id;
        }

        try
        {
            purchase.Update(
                title: title,
                date: date,
                direction: direction,
                amount: amount,
                actualAmount: actualAmount,
                assigneeKind: assigneeKind,
                assigneeUserId: assigneeResolution.Value,
                categoryId: finCategoryId,
                note: note,
                status: status);
        }
        catch (Exception ex)
        {
            return Result<PlannedPurchase>.Fail(ex.Message, ErrorType.Validation);
        }

        var updated = await plannedPurchaseRepository.UpdateAsync(purchase, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result<PlannedPurchase>.Ok(updated);
    }

    /// <summary>
    /// Валидирует пару (kind, userId) и возвращает разрешённый <see cref="UserId"/>
    /// для записи в домен. Для kind=Team или null возвращает null.
    /// </summary>
    private async Task<Result<UserId?>> ResolveAssigneeAsync(
        Guid teamId,
        PlannedPurchaseAssigneeKind? kind,
        Guid? userId,
        CancellationToken ct)
    {
        switch (kind)
        {
            case null:
            case PlannedPurchaseAssigneeKind.Team:
                return Result<UserId?>.Ok(null);

            case PlannedPurchaseAssigneeKind.User:
                if (!userId.HasValue)
                    return Result<UserId?>.Fail("AssigneeUserId is required when AssigneeKind = User.", ErrorType.Validation);
                if (!await IsTeamMemberAsync(teamId, userId.Value, ct))
                    return Result<UserId?>.Fail("Assignee is not a team member.", ErrorType.Validation);
                return Result<UserId?>.Ok(new UserId(userId.Value));

            default:
                return Result<UserId?>.Fail("Unknown AssigneeKind.", ErrorType.Validation);
        }
    }

    public async Task<Result> DeletePlannedPurchaseAsync(Guid userId, Guid purchaseId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);

        var purchase = await plannedPurchaseRepository.GetAsync(purchaseId, ct);
        if (purchase is null)
            return Result.NotFound("Planned purchase not found.");

        if (purchase.TeamId.Id != teamId)
            return Result.Forbidden("Access denied.");

        await plannedPurchaseRepository.DeleteAsync(purchaseId, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    private async Task<bool> IsTeamMemberAsync(Guid teamId, Guid userId, CancellationToken ct)
    {
        var team = await teamRepository.GetAsync(teamId, ct);
        if (team is null) return false;
        return team.TeamMembers.Any(m => m.UserId.Id == userId);
    }
}
