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

    public Guid Id { get; private set; }
    public string CustomerName { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyList<GoodsIssueLine> Lines => _lines;

    // Compile-only stub so the tests can fail on behaviour; the real code follows in the next commit.
    public static Result<GoodsIssue> Create(
        string? customerName,
        IReadOnlyList<GoodsIssueLineInput> lines,
        IReadOnlyCollection<Article> knownArticles,
        IReadOnlyCollection<StockBatch> stock,
        DateOnly today,
        DateTimeOffset createdAt) =>
        throw new NotImplementedException();
}
