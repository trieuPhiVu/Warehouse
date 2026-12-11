using System.Data.Common;

using Microsoft.EntityFrameworkCore;

using Warehouse.Domain.Common;
using Warehouse.Domain.GoodsReceipts;

namespace Warehouse.Application.GoodsReceipts;

public sealed class BookGoodsReceiptHandler(IApplicationDbContext db, TimeProvider clock)
{
    public async Task<Result<Guid>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            // Read, check and write in one transaction: the status change and the
            // movements are saved together or not at all (Week-1-Spec rule 4).
            // Leaving this block without CommitAsync rolls everything back.
            await using var transaction = await db.BeginSerializableTransactionAsync(cancellationToken);

            var receipt = await db.GoodsReceipts
                .Include(r => r.Lines)
                .SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

            if (receipt is null)
            {
                return Result<Guid>.Failure([GoodsReceiptApplicationErrors.NotFound(id)]);
            }

            var movements = receipt.Book(clock.GetUtcNow());
            if (movements.IsFailure)
            {
                return Result<Guid>.Failure(movements.Errors);
            }

            db.StockMovements.AddRange(movements.Value);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception exception) when (ComesFromDatabase(exception))
        {
            // Two requests can both read the draft. PostgreSQL then stops the second one
            // (serialization failure or the unique index). If the receipt is booked now,
            // that was the other request: a conflict, not a crash. Retrying comes in S09.
            // AsNoTracking: ask the database, not the stale copy this request still holds.
            var booked = await db.GoodsReceipts.AsNoTracking().AnyAsync(
                r => r.Id == id && r.Status == GoodsReceiptStatus.Booked, cancellationToken);

            if (booked)
            {
                return Result<Guid>.Failure([GoodsReceiptErrors.AlreadyBooked(id)]);
            }

            throw;
        }

        return Result<Guid>.Success(id);
    }

    // EF wraps a serialization failure (40001) in an InvalidOperationException that only
    // says "transient failure", so look through the inner exceptions. DbException is the
    // ADO.NET base class, which keeps Application free of a reference to Npgsql.
    private static bool ComesFromDatabase(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is DbUpdateException or DbException)
            {
                return true;
            }
        }

        return false;
    }
}
