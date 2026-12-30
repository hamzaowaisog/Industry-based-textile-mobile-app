using HamzaTex.Api.Models;
using HamzaTex.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace HamzaTex.Api.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class PaymentAllocationTests(DatabaseFixture fx)
{
    private const int DirectionReceived = 1, TransModeCash = 1;

    [Fact]
    public async Task Payment_without_allocations_fills_the_oldest_delivered_orders_first()
    {
        await using var scope = fx.NewScope();
        var db = scope.Db();
        var orders = scope.Get<IOrderService>();
        var product = await TestData.ProductAsync(db);
        var customer = await TestData.CustomerAsync(db, fx.AdminUserId);
        await TestData.StockInAsync(scope.Get<IStockMovementsService>(), product.Id, 10, 40m, fx.AdminUserId);

        var older = await TestData.DeliveredOrderAsync(orders, customer.Id, product.Id, 1, 100m, TestData.Today.AddDays(-2), fx.AdminUserId);
        var newer = await TestData.DeliveredOrderAsync(orders, customer.Id, product.Id, 1, 50m, TestData.Today.AddDays(-1), fx.AdminUserId);

        var payment = await scope.Get<IPaymentService>().CreateAsync(new CreatePaymentDto
        {
            PartyClientId = customer.Id,
            PaymentDirectionId = DirectionReceived,
            TransModeId = TransModeCash,
            Amount = 120m,
            PaymentDate = TestData.Today,
        }, fx.AdminUserId);
        Assert.True(payment.Success, payment.Message);

        var allocated = await db.PaymentAllocations.AsNoTracking()
            .Where(a => a.PaymentId == payment.Data!.Id)
            .ToDictionaryAsync(a => a.OrderId!.Value, a => a.AllocatedAmount);
        Assert.Equal(100m, allocated[older]);
        Assert.Equal(20m, allocated[newer]);
    }
}
