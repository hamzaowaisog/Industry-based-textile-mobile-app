using HamzaTex.Api.Data;
using HamzaTex.Api.Entities;
using HamzaTex.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MySql;

namespace HamzaTex.Api.Tests;

/// <summary>
/// One MySQL 8 container for the whole run, migrated and seeded the same way the API does at startup.
/// Tests create their own rows (unique SKUs), so they never depend on each other.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly MySqlContainer _mySql = new MySqlBuilder()
        .WithImage("mysql:8.0")
        .WithUsername("root") // migrations create views; root avoids privilege surprises
        .Build();

    private ServiceProvider _services = null!;

    /// <summary>Admin user every test acts as (RoleId = 1).</summary>
    public int AdminUserId { get; private set; }

    public async Task InitializeAsync()
    {
        await _mySql.StartAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseMySql(_mySql.GetConnectionString(), new MySqlServerVersion(new Version(8, 0, 21))));
        services.AddScoped<INotificationService, NoopNotificationService>();
        services.AddScoped<IStockMovementsService, StockMovementsService>();
        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IPurchaseService, PurchaseService>();
        _services = services.BuildServiceProvider();

        await using var scope = NewScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();
        await SeedData.EnsureSeedDataAsync(db);

        var admin = new ApplicationUser { UserName = "test_admin", Email = "admin@test.local", EmailConfirmed = true, RoleId = 1 };
        db.Users.Add(admin);
        await db.SaveChangesAsync();
        AdminUserId = admin.Id;
    }

    /// <summary>New DI scope = new DbContext, like one HTTP request.</summary>
    public AsyncServiceScope NewScope() => _services.CreateAsyncScope();

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await _mySql.DisposeAsync();
    }
}

/// <summary>All database tests share one container and run one at a time.</summary>
[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "database";
}
