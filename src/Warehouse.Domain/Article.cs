namespace Warehouse.Domain;

public class Article
{
    public Guid Id { get; set; }

    // Business key, e.g. "200101". Unique; the API will look articles up by it.
    public required string Number { get; set; }

    public required string Name { get; set; }
}
