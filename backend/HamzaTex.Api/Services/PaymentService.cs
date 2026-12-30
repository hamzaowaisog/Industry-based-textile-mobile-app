using HamzaTex.Api.Data;
using HamzaTex.Api.Entities;
using HamzaTex.Api.Helpers;
using HamzaTex.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HamzaTex.Api.Services;

/// <summary>
/// Payment management. Handles supplier payments, customer receipts, multi-order FIFO allocation,
/// ledger posting, reversal flow, and unallocated credit tracking.
/// </summary>
public interface IPaymentService
{
    /// <summary>Create a payment. Allocates to orders/purchases (manual or auto-FIFO) and posts a Transaction to the ledger.</summary>
    Task<Response<PaymentDto>> CreateAsync(CreatePaymentDto model, int userId);
    /// <summary>Get payment by ID with allocations. Admin can access any payment; non-admins only their own.</summary>
    Task<Response<PaymentDto>> GetByIdAsync(int id, int userId, bool isAdmin);
    /// <summary>Get all payments paginated, optionally filtered by direction and a search on party name or allocated BillNo (applied before paging). Admin sees all; non-admins see only their own payments.</summary>
    Task<Response<PagedList<PaymentDto>>> GetAllPaginatedAsync(int page, int pageSize, bool includeReversed, int userId, bool isAdmin, int? directionId = null, string? search = null);
    /// <summary>Get aggregate received/paid totals and total count across the full (non-paginated) payment set, excluding reversed payments. Admin sees all; non-admins see only their own payments.</summary>
    Task<Response<PaymentSummaryDto>> GetSummaryAsync(bool includeReversed, int userId, bool isAdmin);
    /// <summary>Get all payments for a specific client. Admin sees all; non-admins see only their own.</summary>
    Task<Response<List<PaymentDto>>> GetAllByClientIdAsync(int clientId, int userId, bool isAdmin);
    /// <summary>Get all payments (unpaginated). Admin sees all; non-admins see only their own. Used for PDF export.</summary>
    Task<Response<List<PaymentDto>>> GetAllAsync(bool includeReversed, int userId, bool isAdmin);
    /// <summary>Update payment notes, date, and mode only. Amount and client cannot be changed. Admin can update any payment; non-admins only their own.</summary>
    Task<Response<PaymentDto>> UpdateByIdAsync(int id, UpdatePaymentDto model, int userId, bool isAdmin);
    /// <summary>Reverse a payment (wrong amount). Creates a reversing Transaction + reversal Payment. Original is marked IsReversed=true.</summary>
    Task<Response<PaymentDto>> ReverseAsync(int id, string? notes, int adminUserId);
    /// <summary>Reverse a payment and re-create it for the correct client. Atomic operation.</summary>
    Task<Response<PaymentDto>> ReverseAndCorrectAsync(int id, ReverseAndCorrectPaymentDto model, int adminUserId);
    /// <summary>Get unallocated credit balance for a client. Admin sees the client's full balance; non-admins see only credit from payments they recorded.</summary>
    Task<Response<UnallocatedCreditDto>> GetUnallocatedCreditAsync(int clientId, int userId, bool isAdmin);
    /// <summary>Hard delete a payment and its allocations. Deletes the linked Transaction. Admin only.</summary>
    Task<Response> DeleteByIdAsync(int id);
    /// <summary>Auto-apply any unallocated credit for a client against a newly delivered order or purchase. Called internally when status transitions to Delivered.</summary>
    Task ApplyUnallocatedCreditAsync(int clientId, int? orderId, int? purchaseId);
}

public class PaymentService : IPaymentService
{
    private readonly ApplicationDbContext _db;
    private readonly IInvoiceService _invoiceService;
    private readonly INotificationService _notification;

    // Seeded direction IDs
    private const int DirectionReceived = 1;
    private const int DirectionPaid = 2;
    private const int DirectionAdjustment = 3;

    // Seeded TransMode IDs
    private const int ModeCash = 1;
    private const int ModeBank = 2;
    private const int ModeCredit = 3;

    // Seeded TransType IDs
    private const int TransTypeDebit = 1;
    private const int TransTypeCredit = 2;

    // Seeded TransCategory IDs
    private const int CatSales = 1;
    private const int CatPurchases = 2;
    private const int CatCashIn = 5;
    private const int CatCashOut = 6;
    private const int CatBankIn = 7;
    private const int CatBankOut = 8;

    // Seeded OrderStatus / PurchaseStatus IDs
    private const int StatusDelivered = 3;
    private const int StatusCancelled = 4;

    // Seeded ClientType IDs
    private const int ClientTypeCustomer = 1;
    private const int ClientTypeSupplier = 2;

    public PaymentService(ApplicationDbContext db, IInvoiceService invoiceService, INotificationService notification)
    {
        _db = db;
        _invoiceService = invoiceService;
        _notification = notification;
    }

    // ──────────────────────────────────────────────────────────────────────────
    // CREATE
    // ──────────────────────────────────────────────────────────────────────────

    public async Task<Response<PaymentDto>> CreateAsync(CreatePaymentDto model, int userId)
    {
        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == model.PartyClientId);
        if (client is null)
            return Response<PaymentDto>.ErrorResponse("Not found", "Client not found.");

        // Direction-client type validation
        if (model.PaymentDirectionId == DirectionReceived && client.ClientTypeId != ClientTypeCustomer)
            return Response<PaymentDto>.ErrorResponse("Validation failed", "Received payments can only be recorded for Customers.");

        // Paid is allowed for both Suppliers (payment) and Customers (refund)
        if (model.PaymentDirectionId == DirectionPaid &&
            client.ClientTypeId != ClientTypeSupplier &&
            client.ClientTypeId != ClientTypeCustomer)
            return Response<PaymentDto>.ErrorResponse("Validation failed", "Invalid client type for this payment direction.");

        // Strip empty allocation items — treat 0 same as null (user may send [{orderId:0}] instead of [])
        var providedAllocations = (model.Allocations ?? [])
            .Where(a => (a.OrderId ?? 0) > 0 || (a.PurchaseId ?? 0) > 0)
            .ToList();

        // Determine ledger posting values
        var (transCategoryId, transTypeId) = GetLedgerPosting(model.PaymentDirectionId, model.TransModeId);

        var hijriOffset = await _db.GetHijriOffsetAsync();
        var paymentDateHijri = string.IsNullOrWhiteSpace(model.PaymentDateHijri)
            ? HijriDateHelper.ToHijriString(model.PaymentDate, hijriOffset)
            : model.PaymentDateHijri;

        var ownTransaction = _db.Database.CurrentTransaction == null;
        var txn = ownTransaction ? await _db.Database.BeginTransactionAsync() : null;
        try
        {
            // Outstanding amounts are read under the lock, so parallel payments can't fill the same order twice.
            await _db.LockClientsAsync(model.PartyClientId);

            // Build allocations (manual or FIFO)
            List<(int? OrderId, int? PurchaseId, decimal Amount)> allocations;
            if (providedAllocations.Count > 0)
            {
                model.Allocations = providedAllocations;
                var validationError = await ValidateManualAllocations(model);
                if (validationError is not null)
                    return Response<PaymentDto>.ErrorResponse("Validation failed", validationError);

                allocations = model.Allocations
                    .Select(a => (a.OrderId, a.PurchaseId, a.AllocatedAmount))
                    .ToList();

                var remaining = model.Amount - allocations.Sum(a => a.Amount);
                if (remaining > 0)
                {
                    var swept = await BuildFifoAllocations(model.PartyClientId, model.PaymentDirectionId, remaining, allocations);
                    allocations.AddRange(swept);
                }
            }
            else
            {
                allocations = await BuildFifoAllocations(model.PartyClientId, model.PaymentDirectionId, model.Amount);
            }

            var payment = new Payment
            {
                PartyClientId = model.PartyClientId,
                PaymentDirectionId = model.PaymentDirectionId,
                TransModeId = model.TransModeId,
                Amount = model.Amount,
                PaymentDate = model.PaymentDate,
                PaymentDateHijri = paymentDateHijri,
                Notes = model.Notes,
                UserId = userId,
                IsReversed = false,
                CreatedAt = DateOnly.FromDateTime(DateTime.UtcNow)
            };
            _db.Payments.Add(payment);
            await _db.SaveChangesAsync();

            // Insert allocations
            var allocationEntities = new List<PaymentAllocation>();
            foreach (var (orderId, purchaseId, amount) in allocations)
            {
                var allocEntity = new PaymentAllocation
                {
                    PaymentId = payment.Id,
                    OrderId = orderId,
                    PurchaseId = purchaseId,
                    AllocatedAmount = amount,
                    CreatedAt = DateOnly.FromDateTime(DateTime.UtcNow)
                };
                _db.PaymentAllocations.Add(allocEntity);
                allocationEntities.Add(allocEntity);
            }

            // Stamp InvoiceId on each allocation — batch-loaded once instead of one query per allocation.
            var (invoiceIdsByOrder, invoiceIdsByPurchase) = await GetInvoiceIdsAsync(
                allocationEntities.Where(a => a.OrderId.HasValue).Select(a => a.OrderId!.Value),
                allocationEntities.Where(a => a.PurchaseId.HasValue).Select(a => a.PurchaseId!.Value));

            foreach (var alloc in allocationEntities)
            {
                if (alloc.OrderId.HasValue && invoiceIdsByOrder.TryGetValue(alloc.OrderId.Value, out var orderInvId))
                    alloc.InvoiceId = orderInvId;
                else if (alloc.PurchaseId.HasValue && invoiceIdsByPurchase.TryGetValue(alloc.PurchaseId.Value, out var purchaseInvId))
                    alloc.InvoiceId = purchaseInvId;
            }

            // Post Transaction to ledger
            // OrderId/PurchaseId set only for single-allocation payments; null when split across multiple
            var singleAlloc = allocations.Count == 1 ? allocations[0] : default;
            int? singleInvoiceId = allocationEntities.Count == 1 ? allocationEntities[0].InvoiceId : null;
            var transaction = new Transaction
            {
                ClientId = model.PartyClientId,
                UserId = userId,
                TransTypeId = transTypeId,
                TransModeId = model.TransModeId,
                TransCategoryId = transCategoryId,
                Amount = model.Amount,
                TransDate = model.PaymentDate,
                TransDateHijri = paymentDateHijri,
                OrderId = singleAlloc.OrderId,
                PurchaseId = singleAlloc.PurchaseId,
                InvoiceId = singleInvoiceId,
                Notes = $"Payment #{payment.Id}: {model.Notes}",
                CreatedAt = DateOnly.FromDateTime(DateTime.UtcNow)
            };
            _db.Transactions.Add(transaction);
            await _db.SaveChangesAsync();

            payment.TransactionId = transaction.Id;
            await _db.SaveChangesAsync();

            // Check if any invoices are now fully paid
            var affectedInvoiceIds = allocationEntities
                .Where(a => a.InvoiceId.HasValue)
                .Select(a => a.InvoiceId!.Value)
                .Distinct();

            foreach (var invoiceId in affectedInvoiceIds)
                await _invoiceService.TryMarkPaidAsync(invoiceId);

            if (ownTransaction) await txn!.CommitAsync();

            // Push notification
            var notifType = model.PaymentDirectionId == DirectionReceived ? "payment_received" : "payment_paid";
            var notifTitle = model.PaymentDirectionId == DirectionReceived ? "Payment Received" : "Payment Made";
            var notifBody = model.PaymentDirectionId == DirectionReceived
                ? $"{client.Name ?? "Client"} paid PKR {model.Amount:F2}"
                : $"PKR {model.Amount:F2} paid to {client.Name ?? "Client"}";
            await _notification.TryCreateAsync(new CreateNotificationDto
            {
                UserId = userId,
                Type = notifType,
                Title = notifTitle,
                Body = notifBody,
                EntityId = payment.Id
            });

            return await GetByIdInternalAsync(payment.Id);
        }
        catch
        {
            if (ownTransaction) await txn!.RollbackAsync();
            throw;
        }
        finally
        {
            if (txn is not null) await txn.DisposeAsync();
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // GET
    // ──────────────────────────────────────────────────────────────────────────

    public async Task<Response<PaymentDto>> GetByIdAsync(int id, int userId, bool isAdmin)
    {
        var result = await GetByIdInternalAsync(id);
        if (!result.Success || result.Data is null)
            return result;

        if (!isAdmin && result.Data.UserId != userId)
            return Response<PaymentDto>.ErrorResponse("Not found", "Payment not found.");

        return result;
    }

    private async Task<Response<PaymentDto>> GetByIdInternalAsync(int id)
    {
        var payment = await PaymentQueryWithIncludes()
            .FirstOrDefaultAsync(p => p.Id == id);

        if (payment is null)
            return Response<PaymentDto>.ErrorResponse("Not found", "Payment not found.");

        return Response<PaymentDto>.SuccessResponse(MapToDto(payment), "Payment retrieved.");
    }

    /// <summary>Base query with the standard Payment includes — single source of truth, was duplicated across 4 read methods.</summary>
    private IQueryable<Payment> PaymentQueryWithIncludes() =>
        _db.Payments
            .AsNoTracking()
            .Include(p => p.PartyClient)
            .Include(p => p.PaymentDirection)
            .Include(p => p.TransMode)
            .Include(p => p.User)
            .Include(p => p.Allocations).ThenInclude(a => a.Order)
            .Include(p => p.Allocations).ThenInclude(a => a.Purchase);

    public async Task<Response<PagedList<PaymentDto>>> GetAllPaginatedAsync(int page, int pageSize, bool includeReversed, int userId, bool isAdmin, int? directionId = null, string? search = null)
    {
        var query = PaymentQueryWithIncludes();

        if (!isAdmin)
            query = query.Where(p => p.UserId == userId);

        if (!includeReversed)
            query = query.Where(p => p.OriginalPaymentId == null);

        if (directionId.HasValue)
            query = query.Where(p => p.PaymentDirectionId == directionId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p => p.PartyClient!.Name.Contains(term) ||
                p.Allocations.Any(a => (a.Order != null && a.Order.BillNo != null && a.Order.BillNo.Contains(term)) ||
                                       (a.Purchase != null && a.Purchase.BillNo != null && a.Purchase.BillNo.Contains(term))));
        }

        query = query.OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.Id);

        var paged = await PagedList<Payment>.CreateAsync(query, page, pageSize);
        var pagedList = new PagedList<PaymentDto>(
            paged.Items.Select(MapToDto).ToList(), paged.Page, paged.PageSize, paged.TotalCount);

        return Response<PagedList<PaymentDto>>.SuccessResponse(pagedList, "Payments retrieved.");
    }

    public async Task<Response<PaymentSummaryDto>> GetSummaryAsync(bool includeReversed, int userId, bool isAdmin)
    {
        var query = _db.Payments.AsNoTracking().Where(p => !p.IsReversed).AsQueryable();

        if (!isAdmin)
            query = query.Where(p => p.UserId == userId);

        if (!includeReversed)
            query = query.Where(p => p.OriginalPaymentId == null);

        var totalReceived = await query.Where(p => p.PaymentDirectionId == DirectionReceived).SumAsync(p => p.Amount);
        var totalPaid = await query.Where(p => p.PaymentDirectionId == DirectionPaid).SumAsync(p => p.Amount);
        var totalCount = await query.CountAsync();

        var summary = new PaymentSummaryDto { TotalReceived = totalReceived, TotalPaid = totalPaid, TotalCount = totalCount };
        return Response<PaymentSummaryDto>.SuccessResponse(summary, "Payment summary fetched.");
    }

    public async Task<Response<List<PaymentDto>>> GetAllByClientIdAsync(int clientId, int userId, bool isAdmin)
    {
        var query = PaymentQueryWithIncludes()
            .Where(p => p.PartyClientId == clientId);

        if (!isAdmin)
            query = query.Where(p => p.UserId == userId);

        var payments = await query.OrderByDescending(p => p.PaymentDate).ToListAsync();

        return Response<List<PaymentDto>>.SuccessResponse(
            payments.Select(MapToDto).ToList(), "Payments retrieved.");
    }

    public async Task<Response<List<PaymentDto>>> GetAllAsync(bool includeReversed, int userId, bool isAdmin)
    {
        var query = PaymentQueryWithIncludes();

        if (!isAdmin)
            query = query.Where(p => p.UserId == userId);

        if (!includeReversed) query = query.Where(p => p.OriginalPaymentId == null);

        var list = await query.OrderByDescending(p => p.PaymentDate).ToListAsync();
        return Response<List<PaymentDto>>.SuccessResponse(list.Select(MapToDto).ToList(), "Payments retrieved.");
    }

    // ──────────────────────────────────────────────────────────────────────────
    // UPDATE
    // ──────────────────────────────────────────────────────────────────────────

    public async Task<Response<PaymentDto>> UpdateByIdAsync(int id, UpdatePaymentDto model, int userId, bool isAdmin)
    {
        var payment = await _db.Payments.FindAsync(id);
        if (payment is null)
            return Response<PaymentDto>.ErrorResponse("Not found", "Payment not found.");
        if (!isAdmin && payment.UserId != userId)
            return Response<PaymentDto>.ErrorResponse("Not found", "Payment not found.");
        if (payment.IsReversed || payment.OriginalPaymentId.HasValue)
            return Response<PaymentDto>.ErrorResponse("Invalid operation", "Cannot update a reversed payment or its reversal.");

        payment.TransModeId = model.TransModeId;
        if (model.PaymentDate.HasValue && model.PaymentDate.Value != payment.PaymentDate)
        {
            payment.PaymentDate = model.PaymentDate.Value;
            payment.PaymentDateHijri = HijriDateHelper.ToHijriString(payment.PaymentDate, await _db.GetHijriOffsetAsync());
        }
        payment.Notes = model.Notes;

        // Keep the ledger row in step: reports read the date and category from there.
        var transaction = payment.TransactionId.HasValue ? await _db.Transactions.FindAsync(payment.TransactionId.Value) : null;
        if (transaction is not null)
        {
            transaction.TransModeId = payment.TransModeId;
            transaction.TransCategoryId = GetLedgerPosting(payment.PaymentDirectionId ?? 0, payment.TransModeId ?? 0).transCategoryId;
            transaction.TransDate = payment.PaymentDate;
            transaction.TransDateHijri = payment.PaymentDateHijri;
            transaction.Notes = $"Payment #{payment.Id}: {payment.Notes}";
        }
        await _db.SaveChangesAsync();

        return await GetByIdInternalAsync(id);
    }

    // ──────────────────────────────────────────────────────────────────────────
    // REVERSAL
    // ──────────────────────────────────────────────────────────────────────────

    public async Task<Response<PaymentDto>> ReverseAsync(int id, string? notes, int adminUserId)
    {
        var original = await _db.Payments.FirstOrDefaultAsync(p => p.Id == id);
        if (original is null)
            return Response<PaymentDto>.ErrorResponse("Not found", "Payment not found.");
        if (original.IsReversed)
            return Response<PaymentDto>.ErrorResponse("Invalid operation", "Payment has already been reversed.");
        if (original.OriginalPaymentId.HasValue)
            return Response<PaymentDto>.ErrorResponse("Invalid operation", "Cannot reverse a reversal payment.");

        var (transCategoryId, transTypeId) = GetLedgerPosting(original.PaymentDirectionId ?? 0, original.TransModeId ?? 0);
        int reversalTransTypeId = transTypeId == TransTypeCredit ? TransTypeDebit : TransTypeCredit;

        var ownTransaction = _db.Database.CurrentTransaction == null;
        var txn = ownTransaction ? await _db.Database.BeginTransactionAsync() : null;
        try
        {
            await _db.LockClientsAsync(original.PartyClientId);

            // Claim the original first, so a simultaneous reversal, edit or delete is rejected here. It must come
            // before the inserts: their foreign key locks this row too, and two reversals would then deadlock.
            original.IsReversed = true;
            await _db.SaveChangesAsync();
            await _db.Entry(original).Collection(p => p.Allocations).LoadAsync();

            // Reversing transaction (negates cash flow)
            var originalSingleAlloc = original.Allocations.Count == 1 ? original.Allocations.First() : null;
            var originalSingleInvoiceId = original.Allocations.Count == 1 ? original.Allocations.First().InvoiceId : null;
            var reversalAmount = (transCategoryId == CatSales || transCategoryId == CatPurchases)
                ? -original.Amount
                : original.Amount;
            var reversalDate = DateOnly.FromDateTime(DateTime.UtcNow);
            var reversalHijriOffset = await _db.GetHijriOffsetAsync();

            var reversalTransaction = new Transaction
            {
                ClientId = original.PartyClientId,
                UserId = adminUserId,
                TransTypeId = reversalTransTypeId,
                TransModeId = original.TransModeId,
                TransCategoryId = transCategoryId,
                Amount = reversalAmount,
                TransDate = reversalDate,
                TransDateHijri = HijriDateHelper.ToHijriString(reversalDate, reversalHijriOffset),
                OrderId = originalSingleAlloc?.OrderId,
                PurchaseId = originalSingleAlloc?.PurchaseId,
                InvoiceId = originalSingleInvoiceId,
                Notes = $"REVERSAL of Payment #{original.Id}: {notes}",
                CreatedAt = DateOnly.FromDateTime(DateTime.UtcNow)
            };
            _db.Transactions.Add(reversalTransaction);
            await _db.SaveChangesAsync();

            // Reversal payment record
            var reversalPayment = new Payment
            {
                PartyClientId = original.PartyClientId,
                PaymentDirectionId = original.PaymentDirectionId,
                TransModeId = original.TransModeId,
                Amount = original.Amount,
                PaymentDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Notes = $"REVERSAL of Payment #{original.Id}: {notes}",
                UserId = adminUserId,
                IsReversed = false,
                OriginalPaymentId = original.Id,
                TransactionId = reversalTransaction.Id,
                CreatedAt = DateOnly.FromDateTime(DateTime.UtcNow)
            };
            _db.Payments.Add(reversalPayment);
            await _db.SaveChangesAsync();

            // Remove original allocations
            _db.PaymentAllocations.RemoveRange(original.Allocations);

            // Link the original to its reversal
            original.ReversedByPaymentId = reversalPayment.Id;
            await _db.SaveChangesAsync();

            if (ownTransaction) await txn!.CommitAsync();

            await _notification.TryCreateAsync(new CreateNotificationDto
            {
                UserId = adminUserId,
                Type = "payment_reversed",
                Title = "Payment Reversed",
                Body = $"Payment of PKR {original.Amount:F2} has been reversed",
                EntityId = reversalPayment.Id
            });

            return await GetByIdInternalAsync(reversalPayment.Id);
        }
        catch
        {
            if (ownTransaction) await txn!.RollbackAsync();
            throw;
        }
        finally
        {
            if (txn is not null) await txn.DisposeAsync();
        }
    }

    public async Task<Response<PaymentDto>> ReverseAndCorrectAsync(int id, ReverseAndCorrectPaymentDto model, int adminUserId)
    {
        var original = await _db.Payments.FirstOrDefaultAsync(p => p.Id == id);
        if (original is null)
            return Response<PaymentDto>.ErrorResponse("Not found", "Payment not found.");
        if (original.IsReversed)
            return Response<PaymentDto>.ErrorResponse("Invalid operation", "Payment has already been reversed.");
        if (original.OriginalPaymentId.HasValue)
            return Response<PaymentDto>.ErrorResponse("Invalid operation", "Cannot reverse a reversal payment.");

        var correctClient = await _db.Clients.FirstOrDefaultAsync(c => c.Id == model.CorrectClientId);
        if (correctClient is null)
            return Response<PaymentDto>.ErrorResponse("Not found", "Correct client not found.");

        // Validate direction-client type for the correct client
        if (original.PaymentDirectionId == DirectionReceived && correctClient.ClientTypeId != ClientTypeCustomer)
            return Response<PaymentDto>.ErrorResponse("Validation failed", "Received payments can only be assigned to Customers.");

        using var txn = await _db.Database.BeginTransactionAsync();
        try
        {
            await _db.LockClientsAsync(original.PartyClientId, model.CorrectClientId);

            // Step 1: Reverse the original
            var reverseResult = await ReverseAsync(id, model.Notes ?? "Wrong client — corrected", adminUserId);
            if (!reverseResult.Success)
            {
                await txn.RollbackAsync();
                return reverseResult;
            }

            // Step 2: Create correction payment for correct client
            var correctionDto = new CreatePaymentDto
            {
                PartyClientId = model.CorrectClientId,
                PaymentDirectionId = original.PaymentDirectionId ?? DirectionAdjustment,
                TransModeId = original.TransModeId ?? ModeCash,
                Amount = original.Amount,
                PaymentDate = original.PaymentDate,
                PaymentDateHijri = original.PaymentDateHijri,
                Notes = $"CORRECTION for Payment #{original.Id}: {model.Notes}",
                Allocations = new List<AllocationItemDto>() // auto-FIFO on correct client
            };

            var createResult = await CreateAsync(correctionDto, adminUserId);
            if (!createResult.Success)
            {
                await txn.RollbackAsync();
                return createResult;
            }

            await txn.CommitAsync();
            return createResult;
        }
        catch
        {
            await txn.RollbackAsync();
            throw;
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // UNALLOCATED CREDIT
    // ──────────────────────────────────────────────────────────────────────────

    public async Task<Response<UnallocatedCreditDto>> GetUnallocatedCreditAsync(int clientId, int userId, bool isAdmin)
    {
        var client = await _db.Clients.FindAsync(clientId);
        if (client is null)
            return Response<UnallocatedCreditDto>.ErrorResponse("Not found", "Client not found.");

        var paidQuery = _db.Payments
            .Where(p => p.PartyClientId == clientId && !p.IsReversed && p.OriginalPaymentId == null)
            .AsQueryable();
        var allocatedQuery = _db.PaymentAllocations
            .Where(a => a.Payment.PartyClientId == clientId && !a.Payment.IsReversed && a.Payment.OriginalPaymentId == null)
            .AsQueryable();

        if (!isAdmin)
        {
            paidQuery = paidQuery.Where(p => p.UserId == userId);
            allocatedQuery = allocatedQuery.Where(a => a.Payment.UserId == userId);
        }

        var totalPaid = await paidQuery.SumAsync(p => (decimal?)p.Amount) ?? 0;
        var totalAllocated = await allocatedQuery.SumAsync(a => (decimal?)a.AllocatedAmount) ?? 0;

        return Response<UnallocatedCreditDto>.SuccessResponse(new UnallocatedCreditDto
        {
            ClientId = clientId,
            ClientName = client.Name,
            UnallocatedAmount = totalPaid - totalAllocated
        }, "Unallocated credit retrieved.");
    }

    // ──────────────────────────────────────────────────────────────────────────
    // DELETE
    // ──────────────────────────────────────────────────────────────────────────

    public async Task<Response> DeleteByIdAsync(int id)
    {
        var payment = await _db.Payments.FirstOrDefaultAsync(p => p.Id == id);
        if (payment is null)
            return Response.ErrorResponse("Not found", "Payment not found.");
        // Deleting one half of the pair would leave the other half alone in the ledger.
        if (payment.IsReversed || payment.OriginalPaymentId.HasValue)
            return Response.ErrorResponse("Invalid operation", "Cannot delete a reversed payment or its reversal.");

        using var txn = await _db.Database.BeginTransactionAsync();
        try
        {
            await _db.LockClientsAsync(payment.PartyClientId);

            // Remove allocations
            await _db.Entry(payment).Collection(p => p.Allocations).LoadAsync();
            _db.PaymentAllocations.RemoveRange(payment.Allocations);

            // Remove linked transaction if exists
            if (payment.TransactionId.HasValue)
            {
                var transaction = await _db.Transactions.FindAsync(payment.TransactionId.Value);
                if (transaction is not null)
                    _db.Transactions.Remove(transaction);
            }

            _db.Payments.Remove(payment);
            await _db.SaveChangesAsync();
            await txn.CommitAsync();

            return Response.SuccessResponse("Payment deleted.");
        }
        catch
        {
            await txn.RollbackAsync();
            throw;
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // APPLY UNALLOCATED CREDIT (called on Order/Purchase Delivered)
    // ──────────────────────────────────────────────────────────────────────────

    public async Task ApplyUnallocatedCreditAsync(int clientId, int? orderId, int? purchaseId)
    {
        // Under the lock, so parallel deliveries can't spend the same advance payment twice.
        await using var txn = await _db.Database.BeginTransactionAsync();
        await _db.LockClientsAsync(clientId);

        // Calculate outstanding balance on the newly delivered document (it may have been cancelled meanwhile)
        decimal documentTotal = 0;
        if (orderId.HasValue)
        {
            var order = await _db.Orders.AsNoTracking().Include(o => o.OrderLines).FirstOrDefaultAsync(o => o.Id == orderId.Value);
            if (order?.StatusId != StatusDelivered) return;
            documentTotal = order.OrderLines.Sum(l => l.Qty * l.UnitPrice);
        }
        else if (purchaseId.HasValue)
        {
            var purchase = await _db.Purchases.AsNoTracking().Include(p => p.PurchaseLines).FirstOrDefaultAsync(p => p.Id == purchaseId.Value);
            if (purchase?.StatusId != StatusDelivered) return;
            documentTotal = purchase.PurchaseLines.Sum(l => l.Qty * l.UnitCost);
        }

        var alreadyAllocated = orderId.HasValue
            ? await _db.PaymentAllocations.Where(a => a.OrderId == orderId && !a.Payment.IsReversed && a.Payment.OriginalPaymentId == null).SumAsync(a => (decimal?)a.AllocatedAmount) ?? 0
            : await _db.PaymentAllocations.Where(a => a.PurchaseId == purchaseId && !a.Payment.IsReversed && a.Payment.OriginalPaymentId == null).SumAsync(a => (decimal?)a.AllocatedAmount) ?? 0;

        decimal outstanding = documentTotal - alreadyAllocated;
        if (outstanding <= 0) return;

        // Find payments for this client that still have unallocated amounts, oldest first
        var payments = await _db.Payments
            .Include(p => p.Allocations)
            .Where(p => p.PartyClientId == clientId && !p.IsReversed && p.OriginalPaymentId == null)
            .OrderBy(p => p.PaymentDate).ThenBy(p => p.Id)
            .ToListAsync();

        // orderId/purchaseId are fixed for this whole call — look up the invoice once, not once per payment iteration.
        int? sharedInvoiceId = null;
        if (orderId.HasValue)
            sharedInvoiceId = (await _db.Invoices.FirstOrDefaultAsync(i => i.OrderId == orderId))?.Id;
        else if (purchaseId.HasValue)
            sharedInvoiceId = (await _db.Invoices.FirstOrDefaultAsync(i => i.PurchaseId == purchaseId))?.Id;

        foreach (var payment in payments)
        {
            if (outstanding <= 0) break;

            var paymentAllocated = payment.Allocations.Sum(a => a.AllocatedAmount);
            var paymentRemaining = payment.Amount - paymentAllocated;
            if (paymentRemaining <= 0) continue;

            var toAllocate = Math.Min(paymentRemaining, outstanding);
            var autoAlloc = new PaymentAllocation
            {
                PaymentId = payment.Id,
                OrderId = orderId,
                PurchaseId = purchaseId,
                AllocatedAmount = toAllocate,
                InvoiceId = sharedInvoiceId,
                CreatedAt = DateOnly.FromDateTime(DateTime.UtcNow)
            };

            _db.PaymentAllocations.Add(autoAlloc);
            outstanding -= toAllocate;
        }

        if (_db.ChangeTracker.HasChanges())
            await _db.SaveChangesAsync();
        await txn.CommitAsync();
    }

    // ──────────────────────────────────────────────────────────────────────────
    // PRIVATE HELPERS
    // ──────────────────────────────────────────────────────────────────────────

    /// <summary>Batch-loads invoice IDs keyed by order/purchase ID, avoiding one query per allocation in the caller's loop.</summary>
    private async Task<(Dictionary<int, int> ByOrderId, Dictionary<int, int> ByPurchaseId)> GetInvoiceIdsAsync(
        IEnumerable<int> orderIds, IEnumerable<int> purchaseIds)
    {
        var orderIdList = orderIds.Distinct().ToList();
        var purchaseIdList = purchaseIds.Distinct().ToList();

        var byOrderId = orderIdList.Count == 0
            ? new Dictionary<int, int>()
            : await _db.Invoices
                .Where(i => i.OrderId != null && orderIdList.Contains(i.OrderId.Value))
                .ToDictionaryAsync(i => i.OrderId!.Value, i => i.Id);

        var byPurchaseId = purchaseIdList.Count == 0
            ? new Dictionary<int, int>()
            : await _db.Invoices
                .Where(i => i.PurchaseId != null && purchaseIdList.Contains(i.PurchaseId.Value))
                .ToDictionaryAsync(i => i.PurchaseId!.Value, i => i.Id);

        return (byOrderId, byPurchaseId);
    }

    /// <summary>Batch-sums already-allocated amounts per order, avoiding one SumAsync per order in the caller's loop.</summary>
    private async Task<Dictionary<int, decimal>> GetAllocatedAmountsByOrderIdsAsync(IEnumerable<int> orderIds)
    {
        var ids = orderIds.Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<int, decimal>();

        return await _db.PaymentAllocations
            .Where(a => a.OrderId != null && ids.Contains(a.OrderId.Value)
                && !a.Payment.IsReversed && a.Payment.OriginalPaymentId == null)
            .GroupBy(a => a.OrderId!.Value)
            .Select(g => new { OrderId = g.Key, Total = g.Sum(a => a.AllocatedAmount) })
            .ToDictionaryAsync(x => x.OrderId, x => x.Total);
    }

    /// <summary>Batch-sums already-allocated amounts per purchase, avoiding one SumAsync per purchase in the caller's loop.</summary>
    private async Task<Dictionary<int, decimal>> GetAllocatedAmountsByPurchaseIdsAsync(IEnumerable<int> purchaseIds)
    {
        var ids = purchaseIds.Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<int, decimal>();

        return await _db.PaymentAllocations
            .Where(a => a.PurchaseId != null && ids.Contains(a.PurchaseId.Value)
                && !a.Payment.IsReversed && a.Payment.OriginalPaymentId == null)
            .GroupBy(a => a.PurchaseId!.Value)
            .Select(g => new { PurchaseId = g.Key, Total = g.Sum(a => a.AllocatedAmount) })
            .ToDictionaryAsync(x => x.PurchaseId, x => x.Total);
    }

    private async Task<string?> ValidateManualAllocations(CreatePaymentDto model)
    {
        foreach (var alloc in model.Allocations)
        {
            if (alloc.OrderId.HasValue && alloc.PurchaseId.HasValue)
                return "An allocation cannot have both OrderId and PurchaseId set.";
            if (!alloc.OrderId.HasValue && !alloc.PurchaseId.HasValue)
                return "Each allocation must have either an OrderId or a PurchaseId.";
        }

        // Batch-load orders/purchases and their allocated totals once instead of per-allocation.
        var orderIds = model.Allocations.Where(a => a.OrderId.HasValue).Select(a => a.OrderId!.Value).Distinct().ToList();
        var purchaseIds = model.Allocations.Where(a => a.PurchaseId.HasValue).Select(a => a.PurchaseId!.Value).Distinct().ToList();

        var orders = orderIds.Count == 0
            ? new List<Order>()
            : await _db.Orders.Include(o => o.OrderLines).Where(o => orderIds.Contains(o.Id)).ToListAsync();
        var purchases = purchaseIds.Count == 0
            ? new List<Purchase>()
            : await _db.Purchases.Include(p => p.PurchaseLines).Where(p => purchaseIds.Contains(p.Id)).ToListAsync();

        var ordersById = orders.ToDictionary(o => o.Id);
        var purchasesById = purchases.ToDictionary(p => p.Id);
        var allocatedByOrder = await GetAllocatedAmountsByOrderIdsAsync(orderIds);
        var allocatedByPurchase = await GetAllocatedAmountsByPurchaseIdsAsync(purchaseIds);

        decimal totalAllocated = 0;
        foreach (var alloc in model.Allocations)
        {
            if (alloc.OrderId.HasValue)
            {
                if (!ordersById.TryGetValue(alloc.OrderId.Value, out var order))
                    return $"Order #{alloc.OrderId} not found.";
                if (order.StatusId != StatusDelivered) return $"Order #{alloc.OrderId} is not yet delivered and cannot receive payment.";

                var orderTotal = order.OrderLines.Sum(l => l.Qty * l.UnitPrice);
                var alreadyAllocated = allocatedByOrder.GetValueOrDefault(alloc.OrderId.Value);
                var outstanding = orderTotal - alreadyAllocated;

                if (alloc.AllocatedAmount > outstanding)
                    return $"Allocation for Order #{alloc.OrderId} exceeds outstanding balance of {outstanding:F2}.";
            }

            if (alloc.PurchaseId.HasValue)
            {
                if (!purchasesById.TryGetValue(alloc.PurchaseId.Value, out var purchase))
                    return $"Purchase #{alloc.PurchaseId} not found.";
                if (purchase.StatusId != StatusDelivered) return $"Purchase #{alloc.PurchaseId} is not yet delivered and cannot receive payment.";

                var purchaseTotal = purchase.PurchaseLines.Sum(l => l.Qty * l.UnitCost);
                var alreadyAllocated = allocatedByPurchase.GetValueOrDefault(alloc.PurchaseId.Value);
                var outstanding = purchaseTotal - alreadyAllocated;

                if (alloc.AllocatedAmount > outstanding)
                    return $"Allocation for Purchase #{alloc.PurchaseId} exceeds outstanding balance of {outstanding:F2}.";
            }

            totalAllocated += alloc.AllocatedAmount;
        }

        if (totalAllocated > model.Amount)
            return $"Total allocated amount ({totalAllocated:F2}) exceeds payment amount ({model.Amount:F2}).";

        return null;
    }

    private async Task<List<(int? OrderId, int? PurchaseId, decimal Amount)>> BuildFifoAllocations(
        int clientId, int directionId, decimal paymentAmount,
        List<(int? OrderId, int? PurchaseId, decimal Amount)>? inFlightAllocations = null)
    {
        var result = new List<(int? OrderId, int? PurchaseId, decimal Amount)>();
        decimal remaining = paymentAmount;

        if (directionId == DirectionReceived)
        {
            // Customer payment — allocate to orders oldest first
            var orders = await _db.Orders
                .Include(o => o.OrderLines)
                .Where(o => o.ClientId == clientId && o.StatusId == StatusDelivered)
                .OrderBy(o => o.OrderDate).ThenBy(o => o.Id)
                .ToListAsync();

            // Batch-load allocated totals once instead of one SumAsync per order in the loop below.
            var allocatedByOrder = await GetAllocatedAmountsByOrderIdsAsync(orders.Select(o => o.Id));

            foreach (var order in orders)
            {
                if (remaining <= 0) break;

                var orderTotal = order.OrderLines.Sum(l => l.Qty * l.UnitPrice);
                var alreadyAllocated = allocatedByOrder.GetValueOrDefault(order.Id);
                var inFlight = inFlightAllocations?.Where(a => a.OrderId == order.Id).Sum(a => a.Amount) ?? 0;
                var outstanding = orderTotal - alreadyAllocated - inFlight;

                if (outstanding <= 0) continue;

                var toAllocate = Math.Min(remaining, outstanding);
                result.Add((order.Id, null, toAllocate));
                remaining -= toAllocate;
            }
        }
        else if (directionId == DirectionPaid)
        {
            // Supplier payment — allocate to purchases oldest first
            var purchases = await _db.Purchases
                .Include(p => p.PurchaseLines)
                .Where(p => p.SupplierId == clientId && p.StatusId == StatusDelivered)
                .OrderBy(p => p.PurchaseDate).ThenBy(p => p.Id)
                .ToListAsync();

            // Batch-load allocated totals once instead of one SumAsync per purchase in the loop below.
            var allocatedByPurchase = await GetAllocatedAmountsByPurchaseIdsAsync(purchases.Select(p => p.Id));

            foreach (var purchase in purchases)
            {
                if (remaining <= 0) break;

                var purchaseTotal = purchase.PurchaseLines.Sum(l => l.Qty * l.UnitCost);
                var alreadyAllocated = allocatedByPurchase.GetValueOrDefault(purchase.Id);
                var inFlight = inFlightAllocations?.Where(a => a.PurchaseId == purchase.Id).Sum(a => a.Amount) ?? 0;
                var outstanding = purchaseTotal - alreadyAllocated - inFlight;

                if (outstanding <= 0) continue;

                var toAllocate = Math.Min(remaining, outstanding);
                result.Add((null, purchase.Id, toAllocate));
                remaining -= toAllocate;
            }
        }
        // Adjustment or no matching orders/purchases → no allocations (unallocated credit)

        return result;
    }

    private static (int transCategoryId, int transTypeId) GetLedgerPosting(int directionId, int modeId)
    {
        return (directionId, modeId) switch
        {
            (DirectionReceived, ModeCash)  => (CatCashIn, TransTypeCredit),
            (DirectionReceived, ModeBank)  => (CatBankIn, TransTypeCredit),
            (DirectionReceived, ModeCredit) => (CatSales, TransTypeCredit),
            (DirectionPaid, ModeCash)      => (CatCashOut, TransTypeDebit),
            (DirectionPaid, ModeBank)      => (CatBankOut, TransTypeDebit),
            (DirectionPaid, ModeCredit)    => (CatPurchases, TransTypeDebit),
            _                              => (CatCashIn, TransTypeCredit) // Adjustment default
        };
    }

    private static PaymentDto MapToDto(Payment p) => new()
    {
        Id = p.Id,
        PartyClientId = p.PartyClientId,
        PartyClientName = p.PartyClient?.Name,
        PaymentDirectionId = p.PaymentDirectionId,
        PaymentDirectionName = p.PaymentDirection?.Name,
        TransModeId = p.TransModeId,
        TransModeName = p.TransMode?.Name,
        Amount = p.Amount,
        PaymentDate = p.PaymentDate,
        PaymentDateHijri = p.PaymentDateHijri,
        PaymentDateHijriDisplay = HijriDateHelper.FormatForDisplay(p.PaymentDateHijri),
        Notes = p.Notes,
        CreatedAt = p.CreatedAt,
        UserId = p.UserId,
        RecordedByName = p.User?.Name,
        IsReversed = p.IsReversed,
        ReversedByPaymentId = p.ReversedByPaymentId,
        OriginalPaymentId = p.OriginalPaymentId,
        IsCashSettled = p.TransModeId != 3,
        Allocations = p.Allocations.Select(a => new PaymentAllocationDto
        {
            Id = a.Id,
            PaymentId = a.PaymentId,
            OrderId = a.OrderId,
            PurchaseId = a.PurchaseId,
            AllocatedAmount = a.AllocatedAmount,
            BillNo = a.Order?.BillNo ?? a.Purchase?.BillNo,
        }).ToList(),
        AllocatedBillNos = string.Join(", ", p.Allocations
            .Select(a => a.Order?.BillNo ?? a.Purchase?.BillNo)
            .Where(b => !string.IsNullOrWhiteSpace(b))),
        UnallocatedAmount = p.Amount - p.Allocations.Sum(a => a.AllocatedAmount),
    };
}
