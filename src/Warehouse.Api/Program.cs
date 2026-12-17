using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;

using Warehouse.Api.GoodsIssues;
using Warehouse.Api.GoodsReceipts;
using Warehouse.Api.Health;
using Warehouse.Api.PurchaseOrders;
using Warehouse.Api.Reservations;
using Warehouse.Api.Stock;
using Warehouse.Application;
using Warehouse.Infrastructure;
using Warehouse.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Warehouse")
    ?? throw new InvalidOperationException(
        "Connection string 'Warehouse' is missing. Set ConnectionStrings__Warehouse.");

// Enums go over the wire as text ("Receipt", "Issue"), not as numbers.
builder.Services.ConfigureHttpJsonOptions(
    options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString);
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

var app = builder.Build();

// Demo convenience only (off by default, on in docker compose): with several Api
// instances starting at once they would race to migrate. Production needs a separate job.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<WarehouseDbContext>().Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapHealthChecks("/health");
app.MapPurchaseOrderEndpoints();
app.MapGoodsReceiptEndpoints();
app.MapGoodsIssueEndpoints();
app.MapReservationEndpoints();
app.MapStockEndpoints();

app.Run();

// Makes the generated Program class visible to WebApplicationFactory in the tests.
public partial class Program;
