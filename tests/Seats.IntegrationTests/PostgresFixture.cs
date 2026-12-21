using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Seats.Api.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace Seats.IntegrationTests;

public sealed class ApiFactory(string connection) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Seats", connection);
        builder.UseSetting("AppOrigin", "http://localhost:3000");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
    }
    public HttpClient Browser()
    {
        var client = CreateClient(new() { BaseAddress = new Uri("http://localhost:3000"), AllowAutoRedirect = false, HandleCookies = true });
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:3000");
        return client;
    }
}

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:18.3").Build();
    public ApiFactory Factory { get; private set; } = null!;
    public string Connection => container.GetConnectionString();
    public async Task InitializeAsync()
    {
        await container.StartAsync();
        await using var db = new SeatsDbContext(new DbContextOptionsBuilder<SeatsDbContext>().UseNpgsql(Connection).Options);
        await db.Database.MigrateAsync();
        Factory = new ApiFactory(Connection);
    }
    public async Task DisposeAsync() { await Factory.DisposeAsync(); await container.DisposeAsync(); }
}

[CollectionDefinition("postgres", DisableParallelization = true)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>;
