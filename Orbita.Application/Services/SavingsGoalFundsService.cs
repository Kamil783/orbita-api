using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;
using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Application.Services;

/// <summary>Moves RUB between a goal and the authorized personal default or shared team source.</summary>
public sealed class SavingsGoalFundsService(
    IAccountRepository accounts,
    IAccountTransactionRepository transactions,
    ICurrencyRepository currencies,
    ISavingsGoalRepository goals,
    IFinanceAccountProvider financeAccounts,
    IDefaultAccountProvider defaultAccounts,
    ITeamProvider teamProvider,
    IUnitOfWork unitOfWork) : ISavingsGoalFundsService
{
    public async Task<Result<SavingsGoal>> MoveAsync(
        Guid userId, SavingsGoal goal, long amount, bool isTopUp, CancellationToken ct = default)
    {
        if (amount <= 0)
            return Result<SavingsGoal>.Fail("Amount must be positive.", ErrorType.Validation);
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        if (goal.TeamId.Id != teamId)
            return Result<SavingsGoal>.Forbidden("Access denied.");
        if (goal.AccountId is null)
            return Result<SavingsGoal>.Conflict("The savings goal is not linked to an account.");
        var savingsAccount = await accounts.GetAsync(goal.AccountId.Id, ct);
        if (savingsAccount is null || savingsAccount.TeamId.Id != teamId)
            return Result<SavingsGoal>.Conflict("The savings account is missing.");
        if (savingsAccount.Scope == AccountScope.Personal && savingsAccount.OwnerUserId?.Id != userId)
            return Result<SavingsGoal>.Forbidden("Only the owner can move funds in this personal savings account.");
        var financeAccount = savingsAccount.Scope == AccountScope.Personal
            ? await defaultAccounts.EnsureAsync(userId, teamId, ct)
            : await financeAccounts.EnsureAsync(teamId, ct);
        if (financeAccount.Id == savingsAccount.Id)
            return Result<SavingsGoal>.Conflict("The savings source and destination must be different accounts.");
        if (financeAccount.Scope == AccountScope.Personal && financeAccount.OwnerUserId?.Id != userId)
            return Result<SavingsGoal>.Forbidden("Only the owner can move funds in this personal account.");
        if (!IsActiveRubAccount(financeAccount, teamId) || !IsActiveRubAccount(savingsAccount, teamId))
            return Result<SavingsGoal>.Conflict("Savings movements require two active RUB accounts of this team.");
        var currency = await currencies.GetAsync("RUB", ct);
        if (currency is null)
            return Result<SavingsGoal>.Conflict("RUB is missing from the currency dictionary.");

        var from = isTopUp ? financeAccount! : savingsAccount!;
        var to = isTopUp ? savingsAccount! : financeAccount!;
        var title = isTopUp ? $"Пополнение цели: {goal.Name}" : $"Снятие с цели: {goal.Name}";
        var transfer = AccountTransfer.Create(from, to, new UserId(userId),
            title[..Math.Min(title.Length, 200)],
            amount / 100m, amount / 100m, DateOnly.FromDateTime(DateTime.UtcNow), currency, currency);

        return await unitOfWork.ExecuteAsync(async token =>
        {
            // A request may have read the goal just before another request closed it.
            // Take the same lock as closure before inserting either transfer leg.
            var currentGoal = await goals.GetForUpdateAsync(goal.Id.Id, token);
            if (currentGoal is null || currentGoal.AccountId != goal.AccountId)
                return Result<SavingsGoal>.Conflict("The savings goal was closed or changed. Reload the page.");
            await transactions.CreateAsync(transfer.Outgoing, token);
            await transactions.CreateAsync(transfer.Incoming, token);
            foreach (var leg in new[] { transfer.Outgoing, transfer.Incoming }.OrderBy(t => t.AccountId!.Id))
            {
                // The predicate is evaluated by the database, protecting concurrent withdrawals.
                var updated = leg.AccountId == goal.AccountId
                    ? await accounts.AdjustBalanceWithFloorAsync(leg.AccountId!.Id, leg.Amount, 0m, token)
                    : await accounts.AdjustBalanceAsync(leg.AccountId!.Id, leg.Amount, token);
                if (updated is null)
                    return Result<SavingsGoal>.Conflict("The account is missing or the savings goal has insufficient funds.");
            }
            var updatedGoal = await goals.GetAsync(goal.Id.Id, token);
            return updatedGoal is null
                ? Result<SavingsGoal>.Conflict("Savings goal not found.")
                : Result<SavingsGoal>.Ok(updatedGoal);
        }, ct);
    }

    private static bool IsActiveRubAccount(Account? account, Guid teamId)
        => account is not null && account.TeamId.Id == teamId && !account.IsArchived && account.CurrencyCode == "RUB";
}
