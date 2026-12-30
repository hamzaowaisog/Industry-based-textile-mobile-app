using HamzaTex.Api.Entities;
using HamzaTex.Api.Models;
using HamzaTex.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace HamzaTex.Api.Tests;

/// <summary>
/// Two requests on the same payment at once. "stale" is the request that read the payment before the other one
/// committed. The payments are unallocated advances: they have no allocation rows that could block a second reversal.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class PaymentConcurrencyTests(DatabaseFixture fx)
{
    private const int DirectionReceived = 1, TransModeCash = 1, TransModeBank = 2, TransTypeDebit = 1, TransTypeCredit = 2;

    [Fact]
    public async Task Reversing_a_payment_in_parallel_reverses_it_once()
    {
        var (paymentId, customerId) = await AdvancePaymentAsync();

        // Each request loads the payment before any of them starts to reverse it.
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var loaded = new CountdownEvent(4);
        var errors = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var scope = fx.NewScope();
            await scope.Db().Payments.Include(p => p.Allocations).SingleAsync(p => p.Id == paymentId);
            if (loaded.Signal()) ready.SetResult();
            await ready.Task;
            return await Record.ExceptionAsync(() => ReverseAsync(scope.Get<IPaymentService>(), paymentId));
        }));

        Assert.Equal([TransTypeCredit, TransTypeDebit], await LedgerAsync(customerId));
        Assert.Equal(3, errors.Count(e => e is not null));
        Assert.All(errors.Where(e => e is not null), e => Assert.IsType<DbUpdateConcurrencyException>(e)); // not a deadlock
    }

    [Fact]
    public async Task Correcting_a_payment_twice_at_once_creates_one_correction()
    {
        var (paymentId, customerId) = await AdvancePaymentAsync();
        await using var stale = fx.NewScope();
        var correctId = (await TestData.CustomerAsync(stale.Db(), fx.AdminUserId)).Id;
        await stale.Db().Payments.SingleAsync(p => p.Id == paymentId);

        await using (var other = fx.NewScope())
            await CorrectAsync(other.Get<IPaymentService>(), paymentId, correctId);
        var error = await Record.ExceptionAsync(() => CorrectAsync(stale.Get<IPaymentService>(), paymentId, correctId));

        Assert.Equal([TransTypeCredit, TransTypeDebit], await LedgerAsync(customerId));
        Assert.Equal([TransTypeCredit], await LedgerAsync(correctId));
        Assert.IsType<DbUpdateConcurrencyException>(error);
    }

    [Fact]
    public async Task Deleting_a_payment_just_reversed_is_rejected()
    {
        var (paymentId, customerId) = await AdvancePaymentAsync();
        await using var stale = fx.NewScope();
        await stale.Db().Payments.SingleAsync(p => p.Id == paymentId);

        await using (var other = fx.NewScope())
            await ReverseAsync(other.Get<IPaymentService>(), paymentId);
        var error = await Record.ExceptionAsync(() => stale.Get<IPaymentService>().DeleteByIdAsync(paymentId));

        Assert.Equal([TransTypeCredit, TransTypeDebit], await LedgerAsync(customerId));
        Assert.IsType<DbUpdateConcurrencyException>(error);
    }

    [Fact]
    public async Task Editing_a_payment_just_reversed_is_rejected()
    {
        var (paymentId, _) = await AdvancePaymentAsync();
        await using var stale = fx.NewScope();
        await stale.Db().Payments.SingleAsync(p => p.Id == paymentId);

        await using (var other = fx.NewScope())
            await ReverseAsync(other.Get<IPaymentService>(), paymentId);
        var error = await Record.ExceptionAsync(() => stale.Get<IPaymentService>()
            .UpdateByIdAsync(paymentId, new UpdatePaymentDto { TransModeId = TransModeBank }, fx.AdminUserId, isAdmin: true));

        await using var check = fx.NewScope();
        Assert.Equal(TransModeCash, (await check.Db().Payments.AsNoTracking().SingleAsync(p => p.Id == paymentId)).TransModeId);
        Assert.IsType<DbUpdateConcurrencyException>(error);
    }

    // ── Setup ───────────────────────────────────────────────────────────────

    private async Task<(int PaymentId, int CustomerId)> AdvancePaymentAsync()
    {
        await using var scope = fx.NewScope();
        var customer = await TestData.CustomerAsync(scope.Db(), fx.AdminUserId);
        var created = await scope.Get<IPaymentService>().CreateAsync(new CreatePaymentDto
        {
            PartyClientId = customer.Id, PaymentDirectionId = DirectionReceived, TransModeId = TransModeCash,
            Amount = 120m, PaymentDate = TestData.Today,
        }, fx.AdminUserId);
        Assert.True(created.Success, created.Message);
        return (created.Data!.Id, customer.Id);
    }

    private async Task ReverseAsync(IPaymentService payments, int paymentId)
    {
        var result = await payments.ReverseAsync(paymentId, "test", fx.AdminUserId);
        Assert.True(result.Success, result.Message);
    }

    private async Task CorrectAsync(IPaymentService payments, int paymentId, int correctClientId)
    {
        var result = await payments.ReverseAndCorrectAsync(paymentId, new ReverseAndCorrectPaymentDto { CorrectClientId = correctClientId }, fx.AdminUserId);
        Assert.True(result.Success, result.Message);
    }

    /// <summary>Credit / Debit of every ledger row of the client, oldest first.</summary>
    private async Task<List<int>> LedgerAsync(int clientId)
    {
        await using var scope = fx.NewScope();
        return await scope.Db().Transactions.AsNoTracking().Where(t => t.ClientId == clientId)
            .OrderBy(t => t.Id).Select(t => t.TransTypeId ?? 0).ToListAsync();
    }
}
