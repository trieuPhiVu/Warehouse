namespace Warehouse.Domain.Stock;

// Stock of one batch, as the caller summed it from the ledger (quantity_delta per article and batch).
public sealed record StockBatch(Guid ArticleId, string BatchNumber, DateOnly BestBeforeDate, int Quantity);

// How much FEFO takes from one batch. Becomes one negative ledger row.
public sealed record BatchPick(string BatchNumber, DateOnly BestBeforeDate, int Quantity);
