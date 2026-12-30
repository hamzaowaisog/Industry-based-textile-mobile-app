using HamzaTex.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace HamzaTex.Api.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class StockMovementsTests(DatabaseFixture fx)
{
    [Fact]
    public async Task Purchases_recalculate_the_weighted_average_cost()
    {
        await using var scope = fx.NewScope();
        var db = scope.Db();
        var stock = scope.Get<IStockMovementsService>();
        var product = await TestData.ProductAsync(db);

        Assert.True((await TestData.StockInAsync(stock, product.Id, 10, 100m, fx.AdminUserId)).Success);
        Assert.True((await TestData.StockInAsync(stock, product.Id, 10, 200m, fx.AdminUserId)).Success);

        var saved = await db.Products.AsNoTracking().SingleAsync(p => p.Id == product.Id);
        Assert.Equal(20m, saved.Quantity);
        Assert.Equal(150m, saved.AverageCost);
    }

    [Fact]
    public async Task Selling_more_than_is_in_stock_is_rejected()
    {
        await using var scope = fx.NewScope();
        var db = scope.Db();
        var stock = scope.Get<IStockMovementsService>();
        var product = await TestData.ProductAsync(db);
        await TestData.StockInAsync(stock, product.Id, 2, 100m, fx.AdminUserId);

        var result = await TestData.SaleAsync(stock, product.Id, 3, 150m, fx.AdminUserId);

        Assert.False(result.Success);
        Assert.Equal("Insufficient stock", result.Message);
        Assert.Equal(2m, (await db.Products.AsNoTracking().SingleAsync(p => p.Id == product.Id)).Quantity);
    }

    // Guards H.1.1: the stock lock may change, this outcome must not.
    [Fact]
    public async Task Parallel_sales_of_the_last_unit_succeed_exactly_once()
    {
        int productId;
        await using (var setup = fx.NewScope())
        {
            productId = (await TestData.ProductAsync(setup.Db())).Id;
            await TestData.StockInAsync(setup.Get<IStockMovementsService>(), productId, 1, 100m, fx.AdminUserId);
        }

        async Task<bool> SellOneAsync()
        {
            await using var scope = fx.NewScope();
            return (await TestData.SaleAsync(scope.Get<IStockMovementsService>(), productId, 1, 150m, fx.AdminUserId)).Success;
        }

        var results = await Task.WhenAll(SellOneAsync(), SellOneAsync());

        Assert.Single(results, sold => sold);
        await using var check = fx.NewScope();
        Assert.Equal(0m, (await check.Db().Products.AsNoTracking().SingleAsync(p => p.Id == productId)).Quantity);
    }

    // The order flow: its transaction has already read the product when another sale commits.
    // MySQL keeps showing it that old snapshot, so the lock must also bring back the latest row.
    [Fact]
    public async Task Sale_inside_an_open_transaction_sees_stock_sold_since_it_started()
    {
        await using var order = fx.NewScope();
        var db = order.Db();
        var stock = order.Get<IStockMovementsService>();
        var productId = (await TestData.ProductAsync(db)).Id;
        await TestData.StockInAsync(stock, productId, 5, 100m, fx.AdminUserId);

        await using var transaction = await db.Database.BeginTransactionAsync();
        Assert.Equal(5m, (await db.Products.SingleAsync(p => p.Id == productId)).Quantity);

        await using (var other = fx.NewScope())
            Assert.True((await TestData.SaleAsync(other.Get<IStockMovementsService>(), productId, 2, 100m, fx.AdminUserId)).Success);

        var tooMany = await TestData.SaleAsync(stock, productId, 4, 200m, fx.AdminUserId);
        var rest = await TestData.SaleAsync(stock, productId, 3, 200m, fx.AdminUserId);
        await transaction.CommitAsync();

        Assert.Equal("Insufficient stock", tooMany.Message);
        Assert.True(rest.Success, rest.Message);
        await using var check = fx.NewScope();
        var saved = await check.Db().Products.AsNoTracking().SingleAsync(p => p.Id == productId);
        Assert.Equal(0m, saved.Quantity);
        Assert.Equal(5m, saved.TotalQuantitySold);
        Assert.Equal(160m, saved.AveragePrice); // (2 × 100 + 3 × 200) / 5
    }

    [Fact]
    public async Task Many_parallel_sales_all_count_and_match_the_serial_averages()
    {
        int productId;
        await using (var setup = fx.NewScope())
        {
            productId = (await TestData.ProductAsync(setup.Db())).Id;
            await TestData.StockInAsync(setup.Get<IStockMovementsService>(), productId, 10, 100m, fx.AdminUserId);
        }

        var results = await Task.WhenAll(Enumerable.Range(1, 10).Select(async i =>
        {
            await using var scope = fx.NewScope();
            return await TestData.SaleAsync(scope.Get<IStockMovementsService>(), productId, 1, i * 10m, fx.AdminUserId);
        }));

        Assert.All(results, r => Assert.True(r.Success, r.Message));
        await using var check = fx.NewScope();
        var saved = await check.Db().Products.AsNoTracking().SingleAsync(p => p.Id == productId);
        Assert.Equal(0m, saved.Quantity);
        Assert.Equal(10m, saved.TotalQuantitySold);
        Assert.Equal(55m, saved.AveragePrice!.Value, 2); // average of 10, 20 … 100, within rounding
    }

    // Product edits and manual-movement replays read, then save, without the stock lock.
    [Fact]
    public async Task Saving_a_product_read_before_a_sale_is_rejected()
    {
        await using var edit = fx.NewScope();
        var db = edit.Db();
        var productId = (await TestData.ProductAsync(db)).Id;
        await TestData.StockInAsync(edit.Get<IStockMovementsService>(), productId, 5, 100m, fx.AdminUserId);
        var stale = await db.Products.SingleAsync(p => p.Id == productId);

        await using (var other = fx.NewScope())
            Assert.True((await TestData.SaleAsync(other.Get<IStockMovementsService>(), productId, 2, 150m, fx.AdminUserId)).Success);

        stale.Quantity = 50;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());

        await using var check = fx.NewScope();
        Assert.Equal(3m, (await check.Db().Products.AsNoTracking().SingleAsync(p => p.Id == productId)).Quantity);
    }
}
