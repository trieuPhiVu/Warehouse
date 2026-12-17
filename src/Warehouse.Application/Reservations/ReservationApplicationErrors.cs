using Warehouse.Domain.Common;

namespace Warehouse.Application.Reservations;

public static class ReservationApplicationErrors
{
    public const string NotFoundCode = "Reservation.NotFound";

    public static Error NotFound(Guid id) =>
        new(NotFoundCode, $"Reservation {id} does not exist.");
}
