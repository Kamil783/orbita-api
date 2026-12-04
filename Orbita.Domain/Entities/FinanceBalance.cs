using Orbita.Domain.ValueObjects;

namespace Orbita.Domain.Entities;

public class FinanceBalance
{
    public TeamId TeamId { get; private set; }
    public long Balance { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private FinanceBalance() { }

    public static FinanceBalance Create(TeamId teamId)
    {
        return new FinanceBalance
        {
            TeamId = teamId,
            Balance = 0,
            UpdatedAt = DateTime.UtcNow
        };
    }

    public static FinanceBalance Restore(
        TeamId teamId,
        long balance,
        DateTime updatedAt)
    {
        return new FinanceBalance
        {
            TeamId = teamId,
            Balance = balance,
            UpdatedAt = updatedAt
        };
    }

    // The balance is a read-only projection of its account.
}
