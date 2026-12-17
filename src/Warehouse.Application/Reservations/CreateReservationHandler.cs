using Microsoft.EntityFrameworkCore;

using Warehouse.Application.Stock;
using Warehouse.Domain.Common;
using Warehouse.Domain.Reservations;

namespace Warehouse.Application.Reservations;

public sealed class CreateReservationHandler(IApplicationDbContext db, TimeProvider clock)
{
    public async Task<Result<Reservation>> HandleAsync(
        string articleNumber, int quantity, CancellationToken cancellationToken)
    {
        // Two requests can both read "80 available" and then insert different reservation
        // rows: no row is written by both, so a row lock or a version column would not
        // notice. Serializable does (write skew). The loser gets 40001; retrying is S09.
        // Leaving without CommitAsync rolls back, so a rejected reservation writes nothing.
        await using var transaction = await db.BeginSerializableTransactionAsync(cancellationToken);

        var article = await db.Articles
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.Number == articleNumber, cancellationToken);

        var available = article is null
            ? []
            : await AvailableStock.ForArticlesAsync(db, [article.Id], cancellationToken);

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var reservation = Reservation.Create(articleNumber, quantity, article, available, today, now);
        if (reservation.IsFailure)
        {
            return reservation;
        }

        db.Reservations.Add(reservation.Value);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return reservation;
    }
}
