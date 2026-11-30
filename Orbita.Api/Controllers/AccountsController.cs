using Microsoft.AspNetCore.Mvc;
using Orbita.Api.Extensions;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Contracts.ApiDto.Wallet.Requests;
using Orbita.Contracts.ApiDto.Wallet.Responses;
using Orbita.Domain.Enums;

namespace Orbita.Api.Controllers;

[Route("api/[controller]")]
public class AccountsController(IAccountService accountService) : AuthorizedControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var res = await accountService.GetAsync(userId, ct);

        return res
            .Map(items => items.Select(ToResponse).ToList())
            .ToActionResult(HttpContext);
    }

    [HttpGet("total")]
    public async Task<IActionResult> GetTotal(CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var res = await accountService.GetTotalAsync(userId, ct);

        return res
            .Map(t => new AccountsTotalResponse
            {
                TotalRub = t.TotalRub,
                Items = t.Items.Select(i => new AccountTotalItemResponse
                {
                    Id = i.Account.Id.Id.ToString(),
                    Name = i.Account.Name,
                    CurrencyCode = i.Account.CurrencyCode,
                    Balance = i.Account.Balance,
                    ConvertedRub = i.ConvertedRub
                }).ToList()
            })
            .ToActionResult(HttpContext);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateAccountRequest request, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        AccountScope? scope = request.Scope switch
        {
            "personal" => AccountScope.Personal,
            "shared" => AccountScope.Shared,
            _ => null
        };

        if (scope is null)
            return Result.Fail("Account scope must be 'personal' or 'shared'.", ErrorType.Validation)
                .ToActionResult(HttpContext);

        var res = await accountService.CreateAsync(
            userId, request.Name, request.CurrencyCode, request.Balance, scope.Value, ct);

        return res
            .Map(ToResponse)
            .ToActionResult(HttpContext);
    }

    [HttpPost("transfers")]
    public async Task<IActionResult> CreateTransfer([FromBody] CreateAccountTransferRequest request, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await accountService.CreateTransferAsync(
            userId, request.FromAccountId, request.ToAccountId, request.Title,
            request.FromAmount, request.ToAmount, request.OccurredOn, ct);

        return result.Map(t => new AccountTransferResponse
        {
            Id = t.Id.ToString(),
            Outgoing = ToTransactionResponse(t.Outgoing),
            Incoming = ToTransactionResponse(t.Incoming)
        }).ToActionResult(HttpContext);
    }

    [HttpPost("{id:guid}/adjustments")]
    public async Task<IActionResult> CreateAdjustment(
        Guid id, [FromBody] CreateAccountAdjustmentRequest request, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await accountService.CreateAdjustmentAsync(
            userId, id, request.Title, request.Amount, request.OccurredOn, ct);

        return result.Map(ToTransactionResponse).ToActionResult(HttpContext);
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateAccountRequest request, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var res = await accountService.UpdateAsync(
            userId, id, request.Name, request.CurrencyCode, request.Balance, ct);

        return res
            .Map(ToResponse)
            .ToActionResult(HttpContext);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var res = await accountService.DeleteAsync(userId, id, ct);
        return res.ToActionResult(HttpContext);
    }

    [HttpGet("transactions")]
    public async Task<IActionResult> GetTransactions([FromQuery] Guid? accountId, [FromQuery] bool withoutAccount, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var res = await accountService.GetTransactionsAsync(userId, accountId, withoutAccount, ct);

        return res
            .Map(items => items.Select(ToTransactionResponse).ToList())
            .ToActionResult(HttpContext);
    }

    [HttpPost("transactions")]
    public async Task<IActionResult> CreateTransaction([FromBody] CreateAccountTransactionRequest request, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        if (!TryResolveOccurredOn(request.OccurredOn, request.Date, out var occurredOn))
            return Result.Fail("Date and occurredOn must refer to the same calendar date.", ErrorType.Validation)
                .ToActionResult(HttpContext);

        var res = await accountService.CreateTransactionAsync(
            userId,
            request.AccountId,
            request.CategoryId,
            request.Title,
            request.Amount,
            occurredOn,
            request.CurrencyCode,
            ct);

        return res
            .Map(ToTransactionResponse)
            .ToActionResult(HttpContext);
    }

    [HttpPatch("transactions/{id:guid}")]
    public async Task<IActionResult> UpdateTransaction(Guid id, [FromBody] UpdateAccountTransactionRequest request, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        if (!TryResolveOccurredOn(request.OccurredOn, request.Date, out var occurredOn))
            return Result.Fail("Date and occurredOn must refer to the same calendar date.", ErrorType.Validation)
                .ToActionResult(HttpContext);

        var res = await accountService.UpdateTransactionAsync(
            userId, id,
            request.CategoryId,
            request.Title,
            request.Amount,
            occurredOn,
            ct);

        return res
            .Map(ToTransactionResponse)
            .ToActionResult(HttpContext);
    }

    [HttpDelete("transactions/{id:guid}")]
    public async Task<IActionResult> DeleteTransaction(Guid id, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var res = await accountService.DeleteTransactionAsync(userId, id, ct);
        return res.ToActionResult(HttpContext);
    }

    private static bool TryResolveOccurredOn(DateOnly? occurredOn, DateTime? legacyDate, out DateOnly? resolved)
    {
        var legacyOccurredOn = legacyDate.HasValue ? DateOnly.FromDateTime(legacyDate.Value) : (DateOnly?)null;
        resolved = occurredOn ?? legacyOccurredOn;
        return !occurredOn.HasValue || !legacyOccurredOn.HasValue || occurredOn == legacyOccurredOn;
    }

    private static AccountTransactionResponse ToTransactionResponse(Domain.Entities.AccountTransaction t) => new()
    {
        Id = t.Id.Id.ToString(),
        AccountId = t.AccountId?.Id.ToString(),
        CreatorId = t.CreatorId.Id.ToString(),
        CategoryId = t.CategoryId?.Id.ToString(),
        Title = t.Title,
        Amount = t.Amount,
        Kind = t.Kind switch
        {
            AccountTransactionKind.Expense => "expense",
            AccountTransactionKind.Income => "income",
            AccountTransactionKind.Transfer => "transfer",
            AccountTransactionKind.Adjustment => "adjustment",
            _ => throw new InvalidOperationException("Invalid transaction kind.")
        },
        TransferGroupId = t.TransferGroupId?.ToString(),
        CurrencyCode = t.CurrencyCode,
        AmountRub = t.AmountRub,
        RateToRub = t.RateToRub,
        RateAt = t.RateAt.HasValue ? new DateTimeOffset(t.RateAt.Value, TimeSpan.Zero).ToUnixTimeMilliseconds() : null,
        IsRateApproximate = t.IsRateApproximate,
        Date = t.OccurredOn.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        Timestamp = new DateTimeOffset(t.OccurredOn.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)).ToUnixTimeMilliseconds(),
        OccurredOn = t.OccurredOn,
        CreatedAt = new DateTimeOffset(t.CreatedAt, TimeSpan.Zero).ToUnixTimeMilliseconds(),
        UpdatedAt = new DateTimeOffset(t.UpdatedAt, TimeSpan.Zero).ToUnixTimeMilliseconds()
    };

    private static AccountResponse ToResponse(Domain.Entities.Account a) => new()
    {
        Id = a.Id.Id.ToString(),
        Name = a.Name,
        CurrencyCode = a.CurrencyCode,
        Balance = a.Balance,
        OpeningBalance = a.OpeningBalance,
        Scope = a.Scope switch
        {
            AccountScope.Personal => "personal",
            AccountScope.Shared => "shared",
            _ => throw new InvalidOperationException("Invalid account scope.")
        },
        OwnerUserId = a.OwnerUserId?.Id.ToString(),
        CreatedAt = new DateTimeOffset(a.CreatedAt, TimeSpan.Zero).ToUnixTimeMilliseconds(),
        UpdatedAt = new DateTimeOffset(a.UpdatedAt, TimeSpan.Zero).ToUnixTimeMilliseconds()
    };
}
