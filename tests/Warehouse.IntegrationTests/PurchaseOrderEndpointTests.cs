using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;

using Testcontainers.PostgreSql;

namespace Warehouse.IntegrationTests;

// S04: POST and GET /purchase-orders over real HTTP and real PostgreSQL. Requests are
// anonymous objects and responses are raw JSON on purpose: the tests pin down the wire
// contract, so renaming a C# DTO cannot silently change it.
public sealed class PurchaseOrderEndpointTests : IAsyncLifetime
{
    private const string WeidenhofId = "11111111-0000-0000-0000-000000000001";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .Build();

    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = ApiFactory.Create(_postgres.GetConnectionString(), migrateOnStartup: true);
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    // The test the slice requires: create, then read back the same order.
    [Fact]
    public async Task PostThenGet_ValidOrder_ReturnsSameOrder()
    {
        // Arrange
        var request = Order("4500012345", ("200101", 200), ("200102", 100));

        // Act
        var created = await _client.PostAsJsonAsync("/purchase-orders", request);

        // Assert
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.Location);

        var response = await _client.GetAsync(created.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var order = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("4500012345", order.GetProperty("number").GetString());
        Assert.Equal(WeidenhofId, order.GetProperty("supplierId").GetString());
        Assert.NotEqual(default, order.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equivalent(
            new[] { ("200101", 200), ("200102", 100) },
            order.GetProperty("lines").EnumerateArray()
                .Select(l => (l.GetProperty("articleNumber").GetString()!, l.GetProperty("quantityOrdered").GetInt32()))
                .ToArray());
    }

    // S03 decision 3a: Domain matches exactly, trimming input is the API's job.
    [Fact]
    public async Task Post_InputWithSurroundingSpaces_IsTrimmed()
    {
        var response = await _client.PostAsJsonAsync(
            "/purchase-orders", Order(" 4500012345 ", (" 200101 ", 10)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await _client.GetFromJsonAsync<JsonElement>(response.Headers.Location);
        Assert.Equal("4500012345", order.GetProperty("number").GetString());
    }

    [Fact]
    public async Task Post_SeveralInvalidFields_ReturnsBadRequestWithAllErrorCodes()
    {
        var response = await _client.PostAsJsonAsync(
            "/purchase-orders", Order("", ("200101", 0), ("999001", 30)));

        await AssertProblem(response, HttpStatusCode.BadRequest,
            "PurchaseOrder.NumberRequired",
            "PurchaseOrder.InvalidQuantity",
            "PurchaseOrder.UnknownArticle");
    }

    // A body without "lines" must be a business error, not a NullReferenceException (500).
    [Fact]
    public async Task Post_MissingLines_ReturnsBadRequest()
    {
        var response = await _client.PostAsJsonAsync(
            "/purchase-orders", new { number = "4500012345", supplierId = WeidenhofId });

        await AssertProblem(response, HttpStatusCode.BadRequest, "PurchaseOrder.NoLines");
    }

    // The column holds 20 characters; without a check the database would answer with a 500.
    [Fact]
    public async Task Post_NumberLongerThanColumn_ReturnsBadRequest()
    {
        var response = await _client.PostAsJsonAsync(
            "/purchase-orders", Order(new string('4', 21), ("200101", 10)));

        await AssertProblem(response, HttpStatusCode.BadRequest, "PurchaseOrder.NumberTooLong");
    }

    [Fact]
    public async Task Post_UnknownSupplier_ReturnsBadRequest()
    {
        var request = new
        {
            number = "4500012345",
            supplierId = Guid.NewGuid(),
            lines = new[] { new { articleNumber = "200101", quantity = 10 } },
        };

        var response = await _client.PostAsJsonAsync("/purchase-orders", request);

        await AssertProblem(response, HttpStatusCode.BadRequest, "PurchaseOrder.SupplierNotFound");
    }

    [Fact]
    public async Task Post_DuplicateNumber_ReturnsConflict()
    {
        // Arrange
        var request = Order("4500012345", ("200101", 10));
        var first = await _client.PostAsJsonAsync("/purchase-orders", request);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        // Act
        var second = await _client.PostAsJsonAsync("/purchase-orders", request);

        // Assert
        await AssertProblem(second, HttpStatusCode.Conflict, "PurchaseOrder.DuplicateNumber");
    }

    [Fact]
    public async Task Get_UnknownId_ReturnsNotFoundProblem()
    {
        var response = await _client.GetAsync($"/purchase-orders/{Guid.NewGuid()}");

        await AssertProblem(response, HttpStatusCode.NotFound, "PurchaseOrder.NotFound");
    }

    private static object Order(string number, params (string Article, int Quantity)[] lines) => new
    {
        number,
        supplierId = WeidenhofId,
        lines = lines.Select(l => new { articleNumber = l.Article, quantity = l.Quantity }),
    };

    // ProblemDetails with an "errors" object keyed by the stable error code.
    private static async Task AssertProblem(
        HttpResponseMessage response, HttpStatusCode status, params string[] errorCodes)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var actual = problem.GetProperty("errors").EnumerateObject().Select(p => p.Name);
        Assert.Equal(errorCodes.Order(), actual.Order());
    }
}
