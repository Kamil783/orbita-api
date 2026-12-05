namespace Orbita.Infrastructure.Entities;

public class FinanceBalanceEntity
{
    public Guid TeamId { get; set; }
    public Guid? CurrentAccountId { get; set; }
    public long Balance { get; set; }
    public DateTime UpdatedAt { get; set; }
}
