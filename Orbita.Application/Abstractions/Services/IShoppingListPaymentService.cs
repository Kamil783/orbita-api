using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;

namespace Orbita.Application.Abstractions.Services;

public interface IShoppingListPaymentService
{
    Task<Result> SyncAsync(Guid userId, ShoppingList list, ShoppingListItem item, CancellationToken ct = default);
    Task<Result> CancelAsync(Guid userId, ShoppingList list, ShoppingListItem item, CancellationToken ct = default);
}
