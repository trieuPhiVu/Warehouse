using Warehouse.Domain.Common;
using Warehouse.Domain.Stock;

namespace Warehouse.Domain.Reservations;

// Active holds stock, Cancelled gives it back. Rows are never deleted (ADR-006).
public enum ReservationStatus
{
    Active,
    Cancelled,
}

// One batch held by a reservation. A record, so tests can compare lines by value.
public sealed record ReservationLine(string BatchNumber, DateOnly BestBeforeDate, int Quantity);

// Holds stock of ONE article, spread over as many batches as FEFO needs (ADR-006).
// It never touches the ledger: stock_movements stays "what is physically on the shelf".
public sealed class Reservation
{
    private readonly List<ReservationLine> _lines = [];

    private Reservation(Guid id, Guid articleId, DateTimeOffset createdAt)
    {
        Id = id;
        ArticleId = articleId;
        Status = ReservationStatus.Active;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid ArticleId { get; private set; }
    public ReservationStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyList<ReservationLine> Lines => _lines;

    // available is what the caller computed per batch: ledger sum minus active reservations.
    // FEFO runs on that, so a batch that is already held is not held twice.
    public static Result<Reservation> Create(
        string articleNumber,
        int quantity,
        Article? article,
        IReadOnlyCollection<StockBatch> available,
        DateOnly today,
        DateTimeOffset createdAt)
    {
        var errors = new List<Error>();

        if (quantity <= 0)
        {
            errors.Add(ReservationErrors.InvalidQuantity(articleNumber, quantity));
        }

        if (article is null)
        {
            errors.Add(ReservationErrors.ArticleNotFound(articleNumber));
        }

        if (errors.Count > 0)
        {
            return Result<Reservation>.Failure(errors);
        }

        var picks = Fefo.Allocate(articleNumber, available, quantity, today);
        if (picks.IsFailure)
        {
            return Result<Reservation>.Failure(picks.Errors);
        }

        var reservation = new Reservation(Guid.NewGuid(), article!.Id, createdAt);
        reservation._lines.AddRange(
            picks.Value.Select(p => new ReservationLine(p.BatchNumber, p.BestBeforeDate, p.Quantity)));

        return Result<Reservation>.Success(reservation);
    }

    // The lines stay: only the status changes, so the history is complete.
    public Result<Guid> Cancel()
    {
        if (Status == ReservationStatus.Cancelled)
        {
            return Result<Guid>.Failure([ReservationErrors.AlreadyCancelled(Id)]);
        }

        Status = ReservationStatus.Cancelled;

        return Result<Guid>.Success(Id);
    }
}
