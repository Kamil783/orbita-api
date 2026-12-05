using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence;

public class OrbitaDbContext(DbContextOptions<OrbitaDbContext> options) : IdentityDbContext<UserEntity, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<RefreshTokenEntity> RefreshTokens => Set<RefreshTokenEntity>();
    public DbSet<RequestLogEntity> RequestLogs => Set<RequestLogEntity>();
    public DbSet<AppLogEntity> AppLogs => Set<AppLogEntity>();
    public DbSet<UserProfileEntity> UserProfiles => Set<UserProfileEntity>();
    public DbSet<AppNotificationEntity> AppNotifications => Set<AppNotificationEntity>();
    public DbSet<BacklogTaskEntity> BacklogTasks => Set<BacklogTaskEntity>();
    public DbSet<CalendarEventEntity> CalendarEvents => Set<CalendarEventEntity>();
    public DbSet<ColumnEntity> Columns => Set<ColumnEntity>();
    public DbSet<TodoItemEntity> TodoItems => Set<TodoItemEntity>();
    public DbSet<WeekTaskSnapshotEntity> WeekTaskSnapshots => Set<WeekTaskSnapshotEntity>();
    public DbSet<WeekEntity> Weeks => Set<WeekEntity>();
    public DbSet<FinanceBalanceEntity> FinanceBalances => Set<FinanceBalanceEntity>();
    public DbSet<FinanceAccountSourceEntity> FinanceAccountSources => Set<FinanceAccountSourceEntity>();
    public DbSet<FinanceCategoryEntity> FinanceCategories => Set<FinanceCategoryEntity>();
    public DbSet<SavingsGoalEntity> SavingsGoals => Set<SavingsGoalEntity>();
    public DbSet<SpendingLimitEntity> SpendingLimits => Set<SpendingLimitEntity>();
    public DbSet<RecurringPaymentEntity> RecurringPayments => Set<RecurringPaymentEntity>();
    public DbSet<PlannedPurchaseEntity> PlannedPurchases => Set<PlannedPurchaseEntity>();
    public DbSet<RecurringTaskEntity> RecurringTasks => Set<RecurringTaskEntity>();
    public DbSet<CurrencyEntity> Currencies => Set<CurrencyEntity>();
    public DbSet<AccountBalanceSnapshotEntity> AccountBalanceSnapshots => Set<AccountBalanceSnapshotEntity>();
    public DbSet<AccountBalanceSnapshotItemEntity> AccountBalanceSnapshotItems => Set<AccountBalanceSnapshotItemEntity>();
    public DbSet<AccountEntity> Accounts => Set<AccountEntity>();
    public DbSet<AccountTransactionEntity> AccountTransactions => Set<AccountTransactionEntity>();
    public DbSet<IdempotentRequestEntity> IdempotentRequests => Set<IdempotentRequestEntity>();
    public DbSet<TeamCapacityEntity> TeamCapacities => Set<TeamCapacityEntity>();
    public DbSet<TimeEntryEntity> TimeEntries => Set<TimeEntryEntity>();
    public DbSet<TeamEntity> Teams => Set<TeamEntity>();
    public DbSet<ShoppingListEntity> ShoppingLists => Set<ShoppingListEntity>();
    public DbSet<ShoppingListItemEntity> ShoppingListItems => Set<ShoppingListItemEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrbitaDbContext).Assembly);
    }
}
