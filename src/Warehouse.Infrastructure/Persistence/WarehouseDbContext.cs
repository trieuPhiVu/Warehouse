using System.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Warehouse.Application;
using Warehouse.Domain;
using Warehouse.Domain.GoodsIssues;
using Warehouse.Domain.GoodsReceipts;
using Warehouse.Domain.PurchaseOrders;
using Warehouse.Domain.Reservations;
using Warehouse.Domain.Stock;

namespace Warehouse.Infrastructure.Persistence;

public class WarehouseDbContext(DbContextOptions<WarehouseDbContext> options) : DbContext(options), IApplicationDbContext
{
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsIssue> GoodsIssues => Set<GoodsIssue>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Reservation> Reservations => Set<Reservation>();

    public Task<IDbContextTransaction> BeginSerializableTransactionAsync(CancellationToken cancellationToken) =>
        Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

    // The two overloads every other SaveChanges call ends up in.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RejectLedgerChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RejectLedgerChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        // Fluent API lives in Infrastructure so Domain stays free of EF attributes.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WarehouseDbContext).Assembly);

    // stock_movements is insert-only; a correction is a new row. This guards tracked
    // changes only: ExecuteUpdate, ExecuteDelete and raw SQL do not pass through here.
    private void RejectLedgerChanges()
    {
        var changed = ChangeTracker.Entries<StockMovement>()
            .Any(e => e.State is EntityState.Modified or EntityState.Deleted);

        if (changed)
        {
            throw new InvalidOperationException(
                "Stock movements are insert-only. Add a correcting movement instead.");
        }
    }
}
