using Warehouse.Domain.Common;

namespace Warehouse.Domain.Reservations;

public static class ReservationErrors
{
    public const string InvalidQuantityCode = "Reservation.InvalidQuantity";
    public const string ArticleNotFoundCode = "Reservation.ArticleNotFound";
    public const string AlreadyCancelledCode = "Reservation.AlreadyCancelled";

    public static Error InvalidQuantity(string articleNumber, int quantity) =>
        new(InvalidQuantityCode, $"Quantity for article {articleNumber} must be greater than 0, was {quantity}.");

    public static Error ArticleNotFound(string articleNumber) =>
        new(ArticleNotFoundCode, $"Article {articleNumber} does not exist.");

    public static Error AlreadyCancelled(Guid id) =>
        new(AlreadyCancelledCode, $"Reservation {id} is already cancelled.");
}
