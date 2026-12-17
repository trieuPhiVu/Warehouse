using Warehouse.Application.GoodsReceipts;
using Warehouse.Application.PurchaseOrders;
using Warehouse.Application.Reservations;
using Warehouse.Application.Stock;
using Warehouse.Domain.Common;
using Warehouse.Domain.GoodsReceipts;
using Warehouse.Domain.Reservations;
using Warehouse.Domain.Stock;

namespace Warehouse.Api;

public static class ProblemResults
{
    // Codes that mean "the request is fine, but the current state forbids it".
    private static readonly HashSet<string> ConflictCodes =
    [
        PurchaseOrderApplicationErrors.DuplicateNumberCode,
        GoodsReceiptErrors.AlreadyBookedCode,
        StockErrors.InsufficientCode,
        ReservationErrors.AlreadyCancelledCode,
    ];

    // Codes for a resource in the URL that does not exist. An unknown order inside the
    // body of POST /goods-receipts is bad input instead, so it stays a 400.
    private static readonly HashSet<string> NotFoundCodes =
    [
        PurchaseOrderApplicationErrors.NotFoundCode,
        GoodsReceiptApplicationErrors.NotFoundCode,
        StockApplicationErrors.ArticleNotFoundCode,
        ReservationApplicationErrors.NotFoundCode,
    ];

    // Turns business errors into a ProblemDetails response. HTTP status codes are decided
    // only here; Application and Domain know nothing about HTTP.
    public static IResult ToProblem(this IReadOnlyList<Error> errors)
    {
        // One code can occur on several lines, so group before building the dictionary.
        var byCode = errors
            .GroupBy(e => e.Code)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Message).ToArray());

        return Results.ValidationProblem(byCode, statusCode: StatusCodeFor(byCode.Keys));
    }

    // The handlers return conflicts and not-found errors on their own, never mixed with
    // validation errors; everything else is bad input.
    private static int StatusCodeFor(IEnumerable<string> codes)
    {
        if (codes.Any(ConflictCodes.Contains))
        {
            return StatusCodes.Status409Conflict;
        }

        return codes.Any(NotFoundCodes.Contains)
            ? StatusCodes.Status404NotFound
            : StatusCodes.Status400BadRequest;
    }
}
