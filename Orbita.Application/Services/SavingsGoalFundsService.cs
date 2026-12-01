using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;
using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Application.Services;

/// <summary>Moves RUB between the dedicated finance account and a goal account.</summary>
public sealed class SavingsGoalFundsService(
    IAccountRepository accounts,
    IAccountTransactionRepository transactions,
    ICurrencyRepository currencies,
    ISavingsGoalRepository goals,
    ITeamRepository teams,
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
        var financeAccountId = await teams.GetFinanceAccountIdAsync(teamId, ct);
        if (!financeAccountId.HasValue || financeAccountId.Value == goal.AccountId.Id)
            return Result<SavingsGoal>.Conflict("A separate finance account must be configured.");

        var financeAccount = await accounts.GetAsync(financeAccountId.Value, ct);
        var savingsAccount = await accounts.GetAsync(goal.AccountId.Id, ct);
        if (!IsSharedRubAccount(financeAccount, teamId) || !IsSharedRubAccount(savingsAccount, teamId))
            return Result<SavingsGoal>.Conflict("Savings movements require two shared RUB accounts of this team.");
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

    private static bool IsSharedRubAccount(Account? account, Guid teamId)
        => account is not null && account.TeamId.Id == teamId && account.Scope == AccountScope.Shared
            && account.OwnerUserId is null && account.CurrencyCode == "RUB";
}
