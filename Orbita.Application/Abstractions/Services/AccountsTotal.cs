using Orbita.Application.Models;
using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;

namespace Orbita.Application.Abstractions.Services;

public sealed record AccountsTotal(decimal TotalRub, IReadOnlyList<AccountTotalItem> Items, BalanceTrend Trend);

public sealed record AccountTotalItem(Account Account, decimal? ConvertedRub, Currency? Currency);
