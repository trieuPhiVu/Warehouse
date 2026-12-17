using Microsoft.EntityFrameworkCore;

using Warehouse.Domain.Common;

namespace Warehouse.Application.Reservations;

public sealed class CancelReservationHandler(IApplicationDbContext db)
{
    // No Serializable transaction: cancelling only INCREASES what is available, so it can
    // never break "available >= 0". Two cancels at once both end in Cancelled.
    public async Task<Result<Guid>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var reservation = await db.Reservations.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (reservation is null)
        {
            return Result<Guid>.Failure([ReservationApplicationErrors.NotFound(id)]);
        }

        var cancelled = reservation.Cancel();
        if (cancelled.IsFailure)
        {
            return cancelled;
        }

        await db.SaveChangesAsync(cancellationToken);

        return cancelled;
    }
}
