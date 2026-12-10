using Microsoft.EntityFrameworkCore;

using Warehouse.Domain.Common;
using Warehouse.Domain.PurchaseOrders;

namespace Warehouse.Application.PurchaseOrders;

public sealed class CreatePurchaseOrderHandler(IApplicationDbContext db, TimeProvider clock)
{
    public async Task<Result<Guid>> HandleAsync(
        string number,
        Guid supplierId,
        IReadOnlyList<PurchaseOrderLineInput> lines,
        CancellationToken cancellationToken)
    {
        // Load only the articles the order mentions, not the whole catalogue.
        var articleNumbers = lines.Select(l => l.ArticleNumber).Distinct().ToList();
        var articles = await db.Articles
            .AsNoTracking()
            .Where(a => articleNumbers.Contains(a.Number))
            .ToListAsync(cancellationToken);

        var order = PurchaseOrder.Create(number, supplierId, lines, articles, clock.GetUtcNow());

        // Reported together with the Domain errors (decision 2b).
        var errors = order.Errors.ToList();
        if (!await db.Suppliers.AnyAsync(s => s.Id == supplierId, cancellationToken))
        {
            errors.Add(PurchaseOrderApplicationErrors.SupplierNotFound(supplierId));
        }

        if (errors.Count > 0)
        {
            return Result<Guid>.Failure(errors);
        }

        if (await NumberExistsAsync(number, cancellationToken))
        {
            return Duplicate(number);
        }

        db.PurchaseOrders.Add(order.Value);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two requests can pass the check above at once; the unique index stops the
            // second one. Anything else is unexpected and stays an exception.
            if (await NumberExistsAsync(number, cancellationToken))
            {
                return Duplicate(number);
            }

            throw;
        }

        return Result<Guid>.Success(order.Value.Id);
    }

    private Task<bool> NumberExistsAsync(string number, CancellationToken cancellationToken) =>
        db.PurchaseOrders.AnyAsync(o => o.Number == number, cancellationToken);

    private static Result<Guid> Duplicate(string number) =>
        Result<Guid>.Failure([PurchaseOrderApplicationErrors.DuplicateNumber(number)]);
}
