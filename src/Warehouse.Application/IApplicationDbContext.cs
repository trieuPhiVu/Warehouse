using Microsoft.EntityFrameworkCore;

using Warehouse.Domain;
using Warehouse.Domain.PurchaseOrders;

namespace Warehouse.Application;

// ADR-004: use cases talk to the database through this interface. No repository layer,
// because DbSet already is a repository and SaveChanges is the unit of work.
public interface IApplicationDbContext
{
    DbSet<Supplier> Suppliers { get; }
    DbSet<Article> Articles { get; }
    DbSet<PurchaseOrder> PurchaseOrders { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
