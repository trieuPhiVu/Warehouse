using Warehouse.Domain.Common;

namespace Warehouse.Domain.PurchaseOrders;

// What the caller asks for: an article by its business number and a quantity in selling units.
public sealed record PurchaseOrderLineInput(string ArticleNumber, int Quantity);

public sealed class PurchaseOrderLine
{
    internal PurchaseOrderLine(Guid id, Guid articleId, int quantityOrdered)
    {
        Id = id;
        ArticleId = articleId;
        QuantityOrdered = quantityOrdered;
    }

    public Guid Id { get; private set; }
    public Guid ArticleId { get; private set; }
    public int QuantityOrdered { get; private set; }
}

public sealed class PurchaseOrder
{
    private readonly List<PurchaseOrderLine> _lines = [];

    private PurchaseOrder(Guid id, string number, Guid supplierId)
    {
        Id = id;
        Number = number;
        SupplierId = supplierId;
    }

    public Guid Id { get; private set; }
    public string Number { get; private set; }
    public Guid SupplierId { get; private set; }
    public IReadOnlyList<PurchaseOrderLine> Lines => _lines;

    // The only way to get a PurchaseOrder: it is valid or it does not exist.
    // knownArticles is the article catalogue, loaded by the caller; Domain never touches the database.
    public static Result<PurchaseOrder> Create(
        string number,
        Guid supplierId,
        IReadOnlyList<PurchaseOrderLineInput> lines,
        IReadOnlyCollection<Article> knownArticles) =>
        throw new NotImplementedException();
}
