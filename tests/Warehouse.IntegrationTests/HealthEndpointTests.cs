using System.Net;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Testcontainers.PostgreSql;

namespace Warehouse.IntegrationTests;

// Boots the real Api in memory (WebApplicationFactory). Only the reachable case needs
// a PostgreSQL container, so the container is started inside that test, not per class.
public sealed class HealthEndpointTests
{
    [Fact]
    public async Task GetHealth_DatabaseReachable_ReturnsOk()
    {
        // Arrange
        await using var postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();
        await postgres.StartAsync();
        await using var factory = ApiFactory.Create(postgres.GetConnectionString());
        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/health");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task GetHealth_DatabaseUnreachable_ReturnsServiceUnavailable()
    {
        // Arrange: nothing listens on port 1, so CanConnectAsync() fails fast. No container needed.
        await using var factory = ApiFactory.Create(
            "Host=127.0.0.1;Port=1;Database=warehouse;Username=x;Password=x;Timeout=2");
        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/health");

        // Assert
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
    }
}

internal static class ApiFactory
{
    // migrateOnStartup null means "leave the setting unset", so tests can see the real default.
    public static WebApplicationFactory<Program> Create(
        string connectionString, bool? migrateOnStartup = null, TimeProvider? clock = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Warehouse", connectionString);
            if (migrateOnStartup is { } flag)
            {
                builder.UseSetting("Database:MigrateOnStartup", flag.ToString());
            }

            // A test clock replaces the system clock, so "today" can be set.
            if (clock is not null)
            {
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<TimeProvider>();
                    services.AddSingleton(clock);
                });
            }
        });
}
