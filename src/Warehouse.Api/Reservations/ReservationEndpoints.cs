using Warehouse.Application.Reservations;

namespace Warehouse.Api.Reservations;

// Everything is nullable: the body comes from outside and may leave anything out.
public sealed record CreateReservationRequest(string? ArticleNumber, int Quantity);

public static class ReservationEndpoints
{
    public static void MapReservationEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/reservations", async (
            CreateReservationRequest request,
            CreateReservationHandler handler,
            CancellationToken cancellationToken) =>
        {
            // Trimming is the Api's job; Domain matches exactly.
            var result = await handler.HandleAsync(
                request.ArticleNumber?.Trim() ?? "", request.Quantity, cancellationToken);

            if (result.IsFailure)
            {
                return result.Errors.ToProblem();
            }

            // GET /reservations/{id} does not exist yet, so the Location does not resolve.
            var reservation = result.Value;
            return Results.Created($"/reservations/{reservation.Id}", new { id = reservation.Id, lines = reservation.Lines });
        });

        app.MapDelete("/reservations/{id:guid}", async (
            Guid id,
            CancelReservationHandler handler,
            CancellationToken cancellationToken) =>
        {
            var result = await handler.HandleAsync(id, cancellationToken);

            return result.IsSuccess ? Results.NoContent() : result.Errors.ToProblem();
        });
    }
}
