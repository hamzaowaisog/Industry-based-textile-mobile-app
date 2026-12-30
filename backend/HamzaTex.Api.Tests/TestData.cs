using HamzaTex.Api.Data;
using HamzaTex.Api.Entities;
using HamzaTex.Api.Helpers;
using HamzaTex.Api.Models;
using HamzaTex.Api.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HamzaTex.Api.Tests;

/// <summary>Small builders shared by every test. Each call creates fresh rows.</summary>
internal static class TestData
{
    public static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    public static ApplicationDbContext Db(this AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    public static T Get<T>(this AsyncServiceScope scope) where T : notnull =>
        scope.ServiceProvider.GetRequiredService<T>();

    public static async Task<Product> ProductAsync(ApplicationDbContext db)
    {
        var product = new Product { Name = "Test fabric", Sku = $"T-{Guid.NewGuid():N}", UnitId = 1, Quantity = 0, IsActive = true, CreatedAt = Today };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return product;
    }

    public static async Task<Client> CustomerAsync(ApplicationDbContext db, int userId)
    {
        var client = new Client { Name = "Test customer", ClientTypeId = (int)ClientTypeEnum.Customer, UserId = userId, IsActive = true, CreatedAt = Today };
        db.Clients.Add(client);
        await db.SaveChangesAsync();
        return client;
    }

    public static Task<Response<StockMovementsDto>> StockInAsync(IStockMovementsService stock, int productId, decimal qty, decimal unitCost, int userId) =>
        stock.CreateAsync(new CreateStockMovementsDto { ProductId = productId, MovementSource = 1, Qty = qty, UnitCost = unitCost, MovementDate = Today }, userId);

    public static Task<Response<StockMovementsDto>> SaleAsync(IStockMovementsService stock, int productId, decimal qty, decimal unitPrice, int userId) =>
        stock.CreateAsync(new CreateStockMovementsDto { ProductId = productId, MovementSource = 2, Qty = qty, UnitPrice = unitPrice, MovementDate = Today }, userId);

    /// <summary>Creates a credit order with one line and delivers it. Returns the order id.</summary>
    public static async Task<int> DeliveredOrderAsync(IOrderService orders, int clientId, int productId, decimal qty, decimal unitPrice, DateOnly date, int userId)
    {
        var created = await orders.CreateAsync(new CreateOrderDto
        {
            ClientId = clientId,
            PaymentTypeId = 2, // Credit: no payment is created on delivery
            OrderDate = date,
            Lines = [new CreateOrderLineDto { ProductId = productId, Qty = qty, UnitPrice = unitPrice }],
        }, userId);
        Assert.True(created.Success, created.Message);

        var delivered = await orders.UpdateByIdAsync(created.Data!.Id, new UpdateOrderDto { StatusId = 3 }, userId, isAdmin: true);
        Assert.True(delivered.Success, delivered.Message);
        return created.Data.Id;
    }
}
