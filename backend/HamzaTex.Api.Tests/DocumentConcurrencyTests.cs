using HamzaTex.Api.Entities;
using HamzaTex.Api.Models;
using HamzaTex.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace HamzaTex.Api.Tests;

/// <summary>
/// Two requests on the same order or purchase at once. "stale" is the request that read the document before
/// the other one committed: its context keeps the old values, exactly as in the gap between read and save.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class DocumentConcurrencyTests(DatabaseFixture fx)
{
    private const int Done = 3, Cancelled = 4; // Delivered / Received, Cancelled

    [Fact]
    public async Task Delivering_an_order_twice_at_once_posts_one_sale()
    {
        var (orderId, productId) = await PendingOrderAsync();
        await using var stale = fx.NewScope();
        await stale.Db().Orders.Include(o => o.OrderLines).SingleAsync(o => o.Id == orderId);

        await SetOrderStatusAsync(orderId, Done);
        var error = await Record.ExceptionAsync(() => SetStatusAsync(stale.Get<IOrderService>(), orderId, Done));

        Assert.Equal([400m], await AmountsAsync(t => t.OrderId == orderId));
        Assert.Equal(16m, await QuantityAsync(productId));
        Assert.IsType<DbUpdateConcurrencyException>(error);
    }

    [Fact]
    public async Task Cancelling_a_delivered_order_twice_at_once_reverses_it_once()
    {
        var (orderId, productId) = await PendingOrderAsync();
        await SetOrderStatusAsync(orderId, Done);
        await using (var other = fx.NewScope()) // enough sold stock that the "sold quantity" check can't hide the bug
            Assert.True((await TestData.SaleAsync(other.Get<IStockMovementsService>(), productId, 4, 100m, fx.AdminUserId)).Success);
        await using var stale = fx.NewScope();
        await stale.Db().Orders.Include(o => o.OrderLines).SingleAsync(o => o.Id == orderId);

        await SetOrderStatusAsync(orderId, Cancelled);
        var error = await Record.ExceptionAsync(() => SetStatusAsync(stale.Get<IOrderService>(), orderId, Cancelled));

        Assert.Equal([400m, -400m], await AmountsAsync(t => t.OrderId == orderId));
        Assert.Equal(16m, await QuantityAsync(productId));
        Assert.IsType<DbUpdateConcurrencyException>(error);
    }

    [Fact]
    public async Task Delivering_an_order_whose_lines_just_changed_is_rejected()
    {
        var (orderId, productId) = await PendingOrderAsync();
        await using var stale = fx.NewScope();
        await stale.Db().Orders.Include(o => o.OrderLines).SingleAsync(o => o.Id == orderId);

        await using (var other = fx.NewScope())
            Assert.True((await EditLinesAsync(other.Get<IOrderService>(), orderId, productId)).Success);
        var error = await Record.ExceptionAsync(() => SetStatusAsync(stale.Get<IOrderService>(), orderId, Done));

        Assert.Empty(await AmountsAsync(t => t.OrderId == orderId));
        Assert.Equal(20m, await QuantityAsync(productId));
        Assert.IsType<DbUpdateConcurrencyException>(error);
    }

    [Fact]
    public async Task Editing_lines_of_an_order_just_delivered_is_rejected()
    {
        var (orderId, productId) = await PendingOrderAsync();
        await using var stale = fx.NewScope();
        await stale.Db().Orders.Include(o => o.OrderLines).SingleAsync(o => o.Id == orderId);

        await SetOrderStatusAsync(orderId, Done);
        var error = await Record.ExceptionAsync(() => EditLinesAsync(stale.Get<IOrderService>(), orderId, productId));

        await using var check = fx.NewScope();
        Assert.Equal(4m, (await check.Db().OrderLines.AsNoTracking().SingleAsync(l => l.OrderId == orderId)).Qty);
        Assert.IsType<DbUpdateConcurrencyException>(error);
    }

    [Fact]
    public async Task Receiving_a_purchase_in_parallel_posts_it_once()
    {
        var (purchaseId, productId) = await PendingPurchaseAsync();

        // Each request loads the purchase before any of them starts to receive it.
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var loaded = new CountdownEvent(4);
        var requests = Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var scope = fx.NewScope();
            await scope.Db().Purchases.Include(p => p.PurchaseLines).SingleAsync(p => p.Id == purchaseId);
            if (loaded.Signal()) ready.SetResult();
            await ready.Task;
            return await Record.ExceptionAsync(() => SetStatusAsync(scope.Get<IPurchaseService>(), purchaseId, Done));
        });
        var errors = await Task.WhenAll(requests);

        Assert.Equal([400m], await AmountsAsync(t => t.PurchaseId == purchaseId));
        Assert.Equal(24m, await QuantityAsync(productId));
        Assert.All(errors.Where(e => e is not null), e => Assert.IsType<DbUpdateConcurrencyException>(e));
    }

    [Fact]
    public async Task Cancelling_a_received_purchase_twice_at_once_reverses_it_once()
    {
        var (purchaseId, productId) = await PendingPurchaseAsync();
        await SetPurchaseStatusAsync(purchaseId, Done);
        await using var stale = fx.NewScope();
        await stale.Db().Purchases.Include(p => p.PurchaseLines).SingleAsync(p => p.Id == purchaseId);

        await SetPurchaseStatusAsync(purchaseId, Cancelled);
        var error = await Record.ExceptionAsync(() => SetStatusAsync(stale.Get<IPurchaseService>(), purchaseId, Cancelled));

        Assert.Equal([400m, -400m], await AmountsAsync(t => t.PurchaseId == purchaseId));
        Assert.Equal(20m, await QuantityAsync(productId));
        Assert.IsType<DbUpdateConcurrencyException>(error);
    }

    [Fact]
    public async Task Receiving_a_purchase_whose_lines_just_changed_is_rejected()
    {
        var (purchaseId, productId) = await PendingPurchaseAsync();
        await using var stale = fx.NewScope();
        await stale.Db().Purchases.Include(p => p.PurchaseLines).SingleAsync(p => p.Id == purchaseId);

        await using (var other = fx.NewScope())
        {
            var edited = await other.Get<IPurchaseService>().UpdateLinesAsync(purchaseId,
                new UpdatePurchaseLinesDto { Lines = [new CreatePurchaseLineDto { ProductId = productId, Qty = 1, UnitCost = 100m }] },
                fx.AdminUserId, isAdmin: true);
            Assert.True(edited.Success, edited.Message);
        }
        var error = await Record.ExceptionAsync(() => SetStatusAsync(stale.Get<IPurchaseService>(), purchaseId, Done));

        Assert.Empty(await AmountsAsync(t => t.PurchaseId == purchaseId));
        Assert.Equal(20m, await QuantityAsync(productId));
        Assert.IsType<DbUpdateConcurrencyException>(error);
    }

    // ── Setup: 20 in stock, then a pending document for 4 × 100 ─────────────

    private async Task<(int OrderId, int ProductId)> PendingOrderAsync()
    {
        await using var scope = fx.NewScope();
        var product = await TestData.ProductAsync(scope.Db());
        var customer = await TestData.CustomerAsync(scope.Db(), fx.AdminUserId);
        await TestData.StockInAsync(scope.Get<IStockMovementsService>(), product.Id, 20, 50m, fx.AdminUserId);
        var created = await scope.Get<IOrderService>().CreateAsync(new CreateOrderDto
        {
            ClientId = customer.Id, PaymentTypeId = 2, OrderDate = TestData.Today,
            Lines = [new CreateOrderLineDto { ProductId = product.Id, Qty = 4, UnitPrice = 100m }],
        }, fx.AdminUserId);
        Assert.True(created.Success, created.Message);
        return (created.Data!.Id, product.Id);
    }

    private async Task<(int PurchaseId, int ProductId)> PendingPurchaseAsync()
    {
        await using var scope = fx.NewScope();
        var db = scope.Db();
        var product = await TestData.ProductAsync(db);
        var supplier = new Client { Name = "Test supplier", ClientTypeId = (int)ClientTypeEnum.Supplier, UserId = fx.AdminUserId, IsActive = true, CreatedAt = TestData.Today };
        db.Clients.Add(supplier);
        await db.SaveChangesAsync();
        await TestData.StockInAsync(scope.Get<IStockMovementsService>(), product.Id, 20, 50m, fx.AdminUserId);
        var created = await scope.Get<IPurchaseService>().CreateAsync(new CreatePurchaseDto
        {
            SupplierId = supplier.Id, PaymentTypeId = 2, PurchaseDate = TestData.Today,
            Lines = [new CreatePurchaseLineDto { ProductId = product.Id, Qty = 4, UnitCost = 100m }],
        }, fx.AdminUserId);
        Assert.True(created.Success, created.Message);
        return (created.Data!.Id, product.Id);
    }

    private async Task SetOrderStatusAsync(int orderId, int statusId)
    {
        await using var scope = fx.NewScope();
        await SetStatusAsync(scope.Get<IOrderService>(), orderId, statusId);
    }

    private async Task SetPurchaseStatusAsync(int purchaseId, int statusId)
    {
        await using var scope = fx.NewScope();
        await SetStatusAsync(scope.Get<IPurchaseService>(), purchaseId, statusId);
    }

    private async Task SetStatusAsync(IOrderService orders, int orderId, int statusId)
    {
        var result = await orders.UpdateByIdAsync(orderId, new UpdateOrderDto { StatusId = statusId }, fx.AdminUserId, isAdmin: true);
        Assert.True(result.Success, result.Message);
    }

    private async Task SetStatusAsync(IPurchaseService purchases, int purchaseId, int statusId)
    {
        var result = await purchases.UpdateByIdAsync(purchaseId, new UpdatePurchaseDto { StatusId = statusId, PaymentTypeId = 2 }, fx.AdminUserId, isAdmin: true);
        Assert.True(result.Success, result.Message);
    }

    private Task<Helpers.Response<OrderDto>> EditLinesAsync(IOrderService orders, int orderId, int productId) =>
        orders.UpdateLinesAsync(orderId,
            new UpdateOrderLinesDto { Lines = [new CreateOrderLineDto { ProductId = productId, Qty = 1, UnitPrice = 100m }] },
            fx.AdminUserId, isAdmin: true);

    private async Task<List<decimal>> AmountsAsync(System.Linq.Expressions.Expression<Func<Transaction, bool>> filter)
    {
        await using var scope = fx.NewScope();
        return await scope.Db().Transactions.AsNoTracking().Where(filter).OrderBy(t => t.Id).Select(t => t.Amount).ToListAsync();
    }

    private async Task<decimal?> QuantityAsync(int productId)
    {
        await using var scope = fx.NewScope();
        return (await scope.Db().Products.AsNoTracking().SingleAsync(p => p.Id == productId)).Quantity;
    }
}
