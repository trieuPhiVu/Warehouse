using Warehouse.Application.PurchaseOrders;
using Warehouse.Domain.Common;

namespace Warehouse.Api;

public static class ProblemResults
{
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

    // The handlers return DuplicateNumber and NotFound on their own, never mixed with
    // validation errors; everything else is bad input.
    private static int StatusCodeFor(IEnumerable<string> codes)
    {
        if (codes.Contains(PurchaseOrderApplicationErrors.DuplicateNumberCode))
        {
            return StatusCodes.Status409Conflict;
        }

        return codes.Contains(PurchaseOrderApplicationErrors.NotFoundCode)
            ? StatusCodes.Status404NotFound
            : StatusCodes.Status400BadRequest;
    }
}
