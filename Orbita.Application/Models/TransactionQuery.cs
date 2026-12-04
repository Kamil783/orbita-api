using Orbita.Domain.Entities;
using Orbita.Domain.Enums;

namespace Orbita.Application.Models;

public sealed record TransactionFilter(
    DateOnly? From = null, DateOnly? To = null, Guid? AccountId = null,
    Guid? CategoryId = null, bool WithoutAccount = false, Guid? CreatorId = null,
    AccountTransactionKind? Kind = null, AccountScope? Scope = null, bool WithoutCategory = false)
{
    public string? Validate() => From > To ? "from must not be later than to."
        : AccountId.HasValue && WithoutAccount ? "accountId and withoutAccount cannot be used together."
        : Scope.HasValue && WithoutAccount ? "scope and withoutAccount cannot be used together."
        : CategoryId.HasValue && WithoutCategory ? "categoryId and withoutCategory cannot be used together."
        : Kind.HasValue && !Enum.IsDefined(Kind.Value) ? "Unknown transaction kind."
        : Scope.HasValue && !Enum.IsDefined(Scope.Value) ? "Unknown account scope."
        : null;
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling((decimal)TotalCount / PageSize);
}

public sealed record CategoryCashFlow(Guid? CategoryId, int OperationCount, decimal IncomeRub, decimal ExpenseRub);
public sealed record DailyCashFlow(DateOnly Date, int OperationCount, decimal IncomeRub, decimal ExpenseRub);

/// <summary>Cash flow in saved RUB values; transfers and adjustments are excluded from income/expenses.</summary>
public sealed record TransactionAnalytics(
    DateOnly? From, DateOnly? To, decimal IncomeRub, decimal ExpenseRub,
    int OperationCount, int ValuedOperationCount, int UnvaluedOperationCount,
    int ApproximateRateCount, int ExcludedTransferCount, int ExcludedAdjustmentCount,
    IReadOnlyList<CategoryCashFlow> Categories, IReadOnlyList<DailyCashFlow> Daily)
{
    public string CurrencyCode => "RUB";
    public decimal NetRub => IncomeRub - ExpenseRub;
    public bool IsComplete => UnvaluedOperationCount == 0;
}
