using Warehouse.Domain.Common;
using Warehouse.Domain.Stock;

namespace Warehouse.Domain.GoodsIssues;

// What the caller asks for. Several inputs for one article are merged before FEFO runs.
public sealed record GoodsIssueLineInput(string ArticleNumber, int Quantity);

// One batch taken for the issue. A record, so tests can compare lines by value.
public sealed record GoodsIssueLine(Guid ArticleId, string BatchNumber, DateOnly BestBeforeDate, int Quantity);

public sealed class GoodsIssue
{
    private readonly List<GoodsIssueLine> _lines = [];

    private GoodsIssue(Guid id, string customerName, DateTimeOffset createdAt)
    {
        Id = id;
        CustomerName = customerName;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public string CustomerName { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyList<GoodsIssueLine> Lines => _lines;

    // knownArticles and stock are loaded by the caller; today comes from TimeProvider in
    // Application, so Domain needs no clock. Either the whole issue is created or nothing is.
    public static Result<GoodsIssue> Create(
        string? customerName,
        IReadOnlyList<GoodsIssueLineInput> lines,
        IReadOnlyCollection<Article> knownArticles,
        IReadOnlyCollection<StockBatch> stock,
        DateOnly today,
        DateTimeOffset createdAt)
    {
        var errors = new List<Error>();

        if (string.IsNullOrWhiteSpace(customerName))
        {
            errors.Add(GoodsIssueErrors.CustomerRequired());
        }

        if (lines.Count == 0)
        {
            errors.Add(GoodsIssueErrors.NoLines());
        }

        // Check every line on its own BEFORE merging: +10 and -10 of one article would
        // otherwise add up to 0 and hide two invalid lines.
        var articlesByNumber = knownArticles.ToDictionary(a => a.Number, StringComparer.Ordinal);
        foreach (var line in lines)
        {
            if (line.Quantity <= 0)
            {
                errors.Add(GoodsIssueErrors.InvalidQuantity(line.ArticleNumber, line.Quantity));
            }

            if (!articlesByNumber.ContainsKey(line.ArticleNumber))
            {
                errors.Add(GoodsIssueErrors.ArticleNotFound(line.ArticleNumber));
            }
        }

        if (errors.Count > 0)
        {
            return Result<GoodsIssue>.Failure(errors);
        }

        // Merge: one request per article, so FEFO runs once per article on the stock as read.
        // GroupBy keeps the order in which each article first appears.
        var requests = lines
            .GroupBy(l => l.ArticleNumber)
            .Select(g => (Article: articlesByNumber[g.Key], Quantity: g.Sum(l => l.Quantity)));

        var issue = new GoodsIssue(Guid.NewGuid(), customerName!, createdAt);

        foreach (var (article, quantity) in requests)
        {
            var batches = stock.Where(b => b.ArticleId == article.Id).ToList();
            var picks = Fefo.Allocate(article.Number, batches, quantity, today);

            if (picks.IsFailure)
            {
                // Keep going: the caller sees every short article at once.
                errors.AddRange(picks.Errors);
                continue;
            }

            issue._lines.AddRange(picks.Value.Select(p =>
                new GoodsIssueLine(article.Id, p.BatchNumber, p.BestBeforeDate, p.Quantity)));
        }

        return errors.Count == 0
            ? Result<GoodsIssue>.Success(issue)
            : Result<GoodsIssue>.Failure(errors);
    }

    // One negative ledger row per batch taken. The caller saves them in the same transaction.
    public IReadOnlyList<StockMovement> ToMovements() =>
        _lines.Select(l => StockMovement.ForIssue(
            Guid.NewGuid(), l.ArticleId, l.BatchNumber, l.BestBeforeDate, l.Quantity, Id, CreatedAt)).ToList();
}
