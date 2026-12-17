using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Warehouse.Domain;
using Warehouse.Domain.GoodsIssues;
using Warehouse.Domain.GoodsReceipts;
using Warehouse.Domain.PurchaseOrders;
using Warehouse.Domain.Reservations;
using Warehouse.Domain.Stock;

namespace Warehouse.Application;

// ADR-004: use cases talk to the database through this interface. No repository layer,
// because DbSet already is a repository and SaveChanges is the unit of work.
public interface IApplicationDbContext
{
    DbSet<Supplier> Suppliers { get; }
    DbSet<Article> Articles { get; }
    DbSet<PurchaseOrder> PurchaseOrders { get; }
    DbSet<GoodsReceipt> GoodsReceipts { get; }
    DbSet<GoodsIssue> GoodsIssues { get; }
    DbSet<StockMovement> StockMovements { get; }
    DbSet<Reservation> Reservations { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    // Isolation levels live in the relational EF package, which Application does not
    // reference, so the interface names the one level the use cases need.
    Task<IDbContextTransaction> BeginSerializableTransactionAsync(CancellationToken cancellationToken);
}
