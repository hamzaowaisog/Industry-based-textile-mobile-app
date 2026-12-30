using HamzaTex.Api.Models;
using HamzaTex.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace HamzaTex.Api.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class OrderLedgerTests(DatabaseFixture fx)
{
    private const int TransCategorySales = 1, TransTypeDebit = 1, TransTypeCredit = 2, StatusCancelled = 4;

    [Fact]
    public async Task Delivering_posts_a_sale_and_cancelling_reverses_it()
    {
        await using var scope = fx.NewScope();
        var db = scope.Db();
        var stock = scope.Get<IStockMovementsService>();
        var orders = scope.Get<IOrderService>();
        var product = await TestData.ProductAsync(db);
        var customer = await TestData.CustomerAsync(db, fx.AdminUserId);
        await TestData.StockInAsync(stock, product.Id, 10, 100m, fx.AdminUserId);

        var orderId = await TestData.DeliveredOrderAsync(orders, customer.Id, product.Id, 4, 150m, TestData.Today, fx.AdminUserId);

        var sale = Assert.Single(await db.Transactions.AsNoTracking().Where(t => t.OrderId == orderId).ToListAsync());
        Assert.Equal(TransCategorySales, sale.TransCategoryId);
        Assert.Equal(TransTypeCredit, sale.TransTypeId);
        Assert.Equal(600m, sale.Amount);
        Assert.Equal(customer.Id, sale.ClientId);
        Assert.Equal(6m, await QuantityAsync(product.Id));

        var cancelled = await orders.UpdateByIdAsync(orderId, new UpdateOrderDto { StatusId = StatusCancelled }, fx.AdminUserId, isAdmin: true);
        Assert.True(cancelled.Success, cancelled.Message);

        var rows = await db.Transactions.AsNoTracking().Where(t => t.OrderId == orderId).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Contains(rows, t => t.TransTypeId == TransTypeDebit && t.Amount == -600m);
        Assert.Equal(0m, rows.Sum(t => t.Amount));
        Assert.Equal(10m, await QuantityAsync(product.Id));
    }

    private async Task<decimal?> QuantityAsync(int productId)
    {
        await using var scope = fx.NewScope();
        return (await scope.Db().Products.AsNoTracking().SingleAsync(p => p.Id == productId)).Quantity;
    }
}
