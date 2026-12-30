using HamzaTex.Api.Entities;
using HamzaTex.Api.Helpers;
using HamzaTex.Api.Models;
using HamzaTex.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace HamzaTex.Api.Tests;

/// <summary>A payment, its ledger row and its allocations must always agree.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class PaymentLedgerTests(DatabaseFixture fx)
{
    private const int DirectionReceived = 1, Cash = 1, Bank = 2, CategoryBankIn = 7, Delivered = 3, Cancelled = 4;

    [Fact]
    public async Task Editing_a_payment_updates_its_ledger_row()
    {
        await using var scope = fx.NewScope();
        var customer = await TestData.CustomerAsync(scope.Db(), fx.AdminUserId);
        var paymentId = await PayAsync(scope.Get<IPaymentService>(), customer.Id, 120m);
        var newDate = TestData.Today.AddDays(-40);

        var edited = await scope.Get<IPaymentService>().UpdateByIdAsync(paymentId,
            new UpdatePaymentDto { TransModeId = Bank, PaymentDate = newDate, Notes = "moved" }, fx.AdminUserId, isAdmin: true);
        Assert.True(edited.Success, edited.Message);

        await using var check = fx.NewScope();
        var payment = await check.Db().Payments.AsNoTracking().Include(p => p.Transaction).SingleAsync(p => p.Id == paymentId);
        var hijri = HijriDateHelper.ToHijriString(newDate, await check.Db().GetHijriOffsetAsync());
        Assert.Equal(hijri, payment.PaymentDateHijri);
        var row = payment.Transaction!;
        Assert.Equal((Bank, CategoryBankIn, newDate, hijri, 120m), (row.TransModeId, row.TransCategoryId, row.TransDate, row.TransDateHijri, row.Amount));
        Assert.Contains("moved", row.Notes);
    }

    [Fact]
    public async Task A_reversed_payment_and_its_reversal_cannot_be_deleted_or_edited()
    {
        await using var scope = fx.NewScope();
        var payments = scope.Get<IPaymentService>();
        var customer = await TestData.CustomerAsync(scope.Db(), fx.AdminUserId);
        var paymentId = await PayAsync(payments, customer.Id, 120m);
        var reversal = await payments.ReverseAsync(paymentId, "test", fx.AdminUserId);
        Assert.True(reversal.Success, reversal.Message);

        foreach (var id in new[] { paymentId, reversal.Data!.Id })
        {
            Assert.False((await payments.DeleteByIdAsync(id)).Success);
            Assert.False((await payments.UpdateByIdAsync(id, new UpdatePaymentDto { TransModeId = Bank }, fx.AdminUserId, isAdmin: true)).Success);
        }
        Assert.Equal(2, await scope.Db().Transactions.CountAsync(t => t.ClientId == customer.Id));
    }

    [Fact]
    public async Task Parallel_payments_never_pay_an_order_twice()
    {
        var (customerId, orderIds) = await OrdersAsync(1);
        await SetStatusAsync(orderIds[0], Delivered);

        var errors = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Record.ExceptionAsync(async () =>
        {
            await using var scope = fx.NewScope();
            await PayAsync(scope.Get<IPaymentService>(), customerId, 100m);
        })));

        await using var check = fx.NewScope();
        Assert.Equal(100m, await check.Db().PaymentAllocations.Where(a => a.OrderId == orderIds[0]).SumAsync(a => a.AllocatedAmount));
        Assert.All(errors, Assert.Null);
        Assert.Equal(300m, (await check.Get<IPaymentService>().GetUnallocatedCreditAsync(customerId, fx.AdminUserId, isAdmin: true)).Data!.UnallocatedAmount);
    }

    [Fact]
    public async Task Parallel_deliveries_never_spend_an_advance_payment_twice()
    {
        var (customerId, orderIds) = await OrdersAsync(6, sharedProduct: false); // a shared product would make them queue
        int paymentId;
        await using (var scope = fx.NewScope())
            paymentId = await PayAsync(scope.Get<IPaymentService>(), customerId, 100m);

        var errors = await Task.WhenAll(orderIds.Select(id => Record.ExceptionAsync(() => SetStatusAsync(id, Delivered))));

        await using var check = fx.NewScope();
        Assert.Equal(100m, await check.Db().PaymentAllocations.Where(a => a.PaymentId == paymentId).SumAsync(a => a.AllocatedAmount));
        Assert.All(errors, Assert.Null);
    }

    // Everything that locks a client, order, payment or product row, all at once for one client.
    // A wrong lock order shows up here as a MySQL deadlock.
    [Fact]
    public async Task Mixed_parallel_work_for_one_client_stays_consistent_and_never_deadlocks()
    {
        var (customerId, orderIds) = await OrdersAsync(12);
        foreach (var id in orderIds[..6]) await SetStatusAsync(id, Delivered);
        var paymentIds = new List<int>();
        await using (var scope = fx.NewScope())
            for (var i = 0; i < 6; i++) paymentIds.Add(await PayAsync(scope.Get<IPaymentService>(), customerId, 150m));

        var work = new List<Func<Task>>();
        for (var i = 0; i < 6; i++)
        {
            var n = i;
            work.Add(() => SetStatusAsync(orderIds[n], Cancelled));
            work.Add(() => SetStatusAsync(orderIds[6 + n], Delivered));
            work.Add(async () => { await using var s = fx.NewScope(); await PayAsync(s.Get<IPaymentService>(), customerId, 70m); });
            work.Add(async () =>
            {
                await using var s = fx.NewScope();
                var result = n % 2 == 0
                    ? (await s.Get<IPaymentService>().ReverseAsync(paymentIds[n], "test", fx.AdminUserId)).Success
                    : (await s.Get<IPaymentService>().DeleteByIdAsync(paymentIds[n])).Success;
                Assert.True(result);
            });
        }
        await Task.WhenAll(work.Select(w => Task.Run(w)));

        await using var check = fx.NewScope();
        var allocations = await check.Db().PaymentAllocations.AsNoTracking()
            .Where(a => a.Payment.PartyClientId == customerId)
            .Select(a => new { a.PaymentId, a.OrderId, a.AllocatedAmount, a.Payment.Amount, a.Payment.IsReversed, a.Order!.StatusId }).ToListAsync();
        Assert.All(allocations, a => Assert.True(a.StatusId == Delivered && !a.IsReversed));
        Assert.All(allocations.GroupBy(a => a.OrderId), g => Assert.True(g.Sum(a => a.AllocatedAmount) <= 100m));
        Assert.All(allocations.GroupBy(a => a.PaymentId), g => Assert.True(g.Sum(a => a.AllocatedAmount) <= g.First().Amount));
    }

    // ── Setup ───────────────────────────────────────────────────────────────

    /// <summary>A customer with pending orders for 1 × 100 each.</summary>
    private async Task<(int CustomerId, List<int> OrderIds)> OrdersAsync(int count, bool sharedProduct = true)
    {
        await using var scope = fx.NewScope();
        var customer = await TestData.CustomerAsync(scope.Db(), fx.AdminUserId);
        var ids = new List<int>();
        Product? product = null;
        for (var i = 0; i < count; i++)
        {
            if (product is null || !sharedProduct)
            {
                product = await TestData.ProductAsync(scope.Db());
                await TestData.StockInAsync(scope.Get<IStockMovementsService>(), product.Id, 100, 50m, fx.AdminUserId);
            }
            var created = await scope.Get<IOrderService>().CreateAsync(new CreateOrderDto
            {
                ClientId = customer.Id, PaymentTypeId = 2, OrderDate = TestData.Today,
                Lines = [new CreateOrderLineDto { ProductId = product.Id, Qty = 1, UnitPrice = 100m }],
            }, fx.AdminUserId);
            Assert.True(created.Success, created.Message);
            ids.Add(created.Data!.Id);
        }
        return (customer.Id, ids);
    }

    private async Task SetStatusAsync(int orderId, int statusId)
    {
        await using var scope = fx.NewScope();
        var result = await scope.Get<IOrderService>().UpdateByIdAsync(orderId, new UpdateOrderDto { StatusId = statusId }, fx.AdminUserId, isAdmin: true);
        Assert.True(result.Success, result.Message);
    }

    private async Task<int> PayAsync(IPaymentService payments, int customerId, decimal amount)
    {
        var created = await payments.CreateAsync(new CreatePaymentDto
        {
            PartyClientId = customerId, PaymentDirectionId = DirectionReceived, TransModeId = Cash, Amount = amount, PaymentDate = TestData.Today,
        }, fx.AdminUserId);
        Assert.True(created.Success, created.Message);
        return created.Data!.Id;
    }
}
