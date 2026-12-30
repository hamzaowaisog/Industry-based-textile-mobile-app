using HamzaTex.Api.Data;
using HamzaTex.Api.Entities;
using HamzaTex.Api.Helpers;
using HamzaTex.Api.Models;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace HamzaTex.Api.Services;

/// <summary>Invoice management — auto-generation, lifecycle, rich query, and PDF support.</summary>
public interface IInvoiceService
{
    /// <summary>Create a standalone invoice (no linked Order/Purchase). Staff or Admin.</summary>
    Task<Response<InvoiceDto>> CreateAsync(CreateInvoiceDto model, int userId);
    /// <summary>Get full invoice detail by ID including lines and linked transactions. Admin can access any invoice; non-admins only invoices they created.</summary>
    Task<Response<InvoiceDetailDto>> GetByIdAsync(int id, int userId, bool isAdmin);
    /// <summary>Get all invoices paginated with rich data. Admin sees all; staff see invoices they created.</summary>
    Task<Response<PagedList<InvoiceDto>>> GetAllPaginatedAsync(int page, int pageSize, int userId, bool isAdmin, int maxPageSize = 100);
    /// <summary>Get aggregate receivable/payable totals (excluding cancelled invoices) and total count across the full invoice set. Admin sees all; staff see invoices they created.</summary>
    Task<Response<InvoiceSummaryDto>> GetSummaryAsync(int userId, bool isAdmin);
    /// <summary>Get all invoices for a client with aggregate stats. Admin sees all; non-admins see only invoices they created.</summary>
    Task<Response<InvoiceByClientDto>> GetAllByClientIdAsync(int clientId, int userId, bool isAdmin);
    /// <summary>Filter invoices by statusId, clientId, dateFrom, dateTo. Admin sees all matches; non-admins see only invoices they created.</summary>
    Task<Response<List<InvoiceDto>>> GetFilteredAsync(int? statusId, int? clientId, DateOnly? dateFrom, DateOnly? dateTo, int userId, bool isAdmin);
    /// <summary>Update invoice status, dueDate, notes, totalAmount, and/or lines.</summary>
    Task<Response<InvoiceDto>> UpdateByIdAsync(int id, UpdateInvoiceDto model);
    /// <summary>Delete invoice. Only allowed for Draft status within 1 year of creation.</summary>
    Task<Response> DeleteByIdAsync(int id);
    /// <summary>Auto-create a Draft invoice from a newly created Order. Called by OrderService.</summary>
    Task<InvoiceDto?> CreateFromOrderAsync(int orderId, int userId);
    /// <summary>Auto-create a Draft invoice from a newly created Purchase. Called by PurchaseService.</summary>
    Task<InvoiceDto?> CreateFromPurchaseAsync(int purchaseId, int userId);
    /// <summary>Transition invoice to Issued and stamp IssueDate. Called when Order/Purchase → Delivered.</summary>
    Task UpdateStatusOnDeliveryAsync(int? orderId, int? purchaseId);
    /// <summary>Transition invoice to Cancelled. Called when Order/Purchase → Cancelled.</summary>
    Task CancelByOrderOrPurchaseAsync(int? orderId, int? purchaseId);
    /// <summary>Flip invoice to Paid if total allocations >= TotalAmount. Called by PaymentService.</summary>
    Task TryMarkPaidAsync(int invoiceId);
    /// <summary>Generate the next invoice number for the current year (INV-YYYY-NNNN).</summary>
    Task<string> GenerateInvoiceNumberAsync();
}

public class InvoiceService : IInvoiceService
{
    private readonly ApplicationDbContext _db;
    private readonly INotificationService _notification;

    private const int StatusDraft     = 1;
    private const int StatusIssued    = 2;
    private const int StatusPaid      = 3;
    private const int StatusCancelled = 4;

    public InvoiceService(ApplicationDbContext db, INotificationService notification)
    {
        _db = db;
        _notification = notification;
    }

    // ── Number generation ────────────────────────────────────────────────────

    public async Task<string> GenerateInvoiceNumberAsync()
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"INV-{year}-";

        var lastNumber = await _db.Invoices.AsNoTracking()
            .Where(i => i.InvoiceNumber.StartsWith(prefix))
            .OrderByDescending(i => i.InvoiceNumber)
            .Select(i => i.InvoiceNumber)
            .FirstOrDefaultAsync();

        var seq = 1;
        if (lastNumber is not null)
        {
            var parts = lastNumber.Split('-');
            if (parts.Length == 3 && int.TryParse(parts[2], out var last))
                seq = last + 1;
        }

        return $"{prefix}{seq:D4}";
    }

    /// <summary>
    /// Assigns an invoice number and saves a newly-built invoice, retrying with a freshly generated
    /// number if a concurrent create wins the race on the unique <c>IX_invoices_number</c> index —
    /// <see cref="GenerateInvoiceNumberAsync"/> picks "last + 1" with no locking, so two concurrent
    /// creates in the same year can compute the same next number.
    /// </summary>
    private async Task SaveNewInvoiceAsync(Invoice invoice, int maxAttempts = 8)
    {
        invoice.InvoiceNumber = await GenerateInvoiceNumberAsync();
        await _db.Invoices.AddAsync(invoice);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _db.SaveChangesAsync();
                return;
            }
            catch (DbUpdateException ex) when (attempt < maxAttempts && IsDuplicateInvoiceNumber(ex))
            {
                invoice.InvoiceNumber = await GenerateInvoiceNumberAsync();
            }
        }
    }

    private static bool IsDuplicateInvoiceNumber(DbUpdateException ex) =>
        ex.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry } mysqlEx
            && mysqlEx.Message.Contains("invoices_number", StringComparison.OrdinalIgnoreCase);

    // ── Create (standalone) ──────────────────────────────────────────────────

    public async Task<Response<InvoiceDto>> CreateAsync(CreateInvoiceDto model, int userId)
    {
        if (model.OrderId is not null && model.PurchaseId is not null)
            return Response<InvoiceDto>.ErrorResponse("Validation failed", "Cannot link to both Order and Purchase.");

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == model.ClientId);
        if (client is null)
            return Response<InvoiceDto>.ErrorResponse("Not found", "Client not found.");

        var issueDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var hijriOffset = await _db.GetHijriOffsetAsync();
        var issueDateHijri = HijriDateHelper.ToHijriString(issueDate, hijriOffset);
        var dueDateHijri = model.DueDate is null
            ? null
            : (string.IsNullOrWhiteSpace(model.DueDateHijri)
                ? HijriDateHelper.ToHijriString(model.DueDate.Value, hijriOffset)
                : model.DueDateHijri);

        var invoice = new Invoice
        {
            OrderId         = model.OrderId,
            PurchaseId      = model.PurchaseId,
            ClientId        = model.ClientId,
            InvoiceStatusId = StatusDraft,
            IssueDate       = issueDate,
            IssueDateHijri  = issueDateHijri,
            DueDate         = model.DueDate,
            DueDateHijri    = dueDateHijri,
            TotalAmount     = model.TotalAmount,
            Notes           = model.Notes,
            CreatedByUserId = userId,
            CreatedAt       = DateOnly.FromDateTime(DateTime.UtcNow),
        };

        foreach (var l in model.Lines)
        {
            invoice.InvoiceLines.Add(new InvoiceLine
            {
                ProductName = l.ProductName,
                Qty         = l.Qty,
                UnitPrice   = l.UnitPrice,
                LineTotal   = l.Qty * l.UnitPrice
            });
        }

        await SaveNewInvoiceAsync(invoice);

        var saved = await LoadInvoiceWithIncludes(invoice.Id);
        return Response<InvoiceDto>.SuccessResponse(ToDto(saved!), "Invoice created.");
    }

    // ── Auto-create from Order ───────────────────────────────────────────────

    public async Task<InvoiceDto?> CreateFromOrderAsync(int orderId, int userId)
    {
        var order = await _db.Orders
            .Include(o => o.OrderLines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order is null) return null;

        var total  = order.OrderLines.Sum(l => l.Qty * l.UnitPrice);
        var issueDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var hijriOffset = await _db.GetHijriOffsetAsync();

        var invoice = new Invoice
        {
            OrderId         = orderId,
            ClientId        = order.ClientId ?? 0,
            InvoiceStatusId = StatusDraft,
            IssueDate       = issueDate,
            IssueDateHijri  = HijriDateHelper.ToHijriString(issueDate, hijriOffset),
            TotalAmount     = total,
            CreatedByUserId = userId,
            CreatedAt       = DateOnly.FromDateTime(DateTime.UtcNow),
        };

        foreach (var l in order.OrderLines)
        {
            invoice.InvoiceLines.Add(new InvoiceLine
            {
                ProductName = l.Product?.Name ?? $"Product #{l.ProductId}",
                Qty         = l.Qty,
                UnitPrice   = l.UnitPrice,
                LineTotal   = l.Qty * l.UnitPrice
            });
        }

        await SaveNewInvoiceAsync(invoice);

        var saved = await LoadInvoiceWithIncludes(invoice.Id);
        return saved is not null ? ToDto(saved) : null;
    }

    // ── Auto-create from Purchase ────────────────────────────────────────────

    public async Task<InvoiceDto?> CreateFromPurchaseAsync(int purchaseId, int userId)
    {
        var purchase = await _db.Purchases
            .Include(p => p.PurchaseLines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(p => p.Id == purchaseId);

        if (purchase is null) return null;

        var total  = purchase.PurchaseLines.Sum(l => l.Qty * l.UnitCost);
        var issueDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var hijriOffset = await _db.GetHijriOffsetAsync();

        var invoice = new Invoice
        {
            PurchaseId      = purchaseId,
            ClientId        = purchase.SupplierId ?? 0,
            InvoiceStatusId = StatusDraft,
            IssueDate       = issueDate,
            IssueDateHijri  = HijriDateHelper.ToHijriString(issueDate, hijriOffset),
            TotalAmount     = total,
            CreatedByUserId = userId,
            CreatedAt       = DateOnly.FromDateTime(DateTime.UtcNow),
        };

        foreach (var l in purchase.PurchaseLines)
        {
            invoice.InvoiceLines.Add(new InvoiceLine
            {
                ProductName = l.Product?.Name ?? $"Product #{l.ProductId}",
                Qty         = l.Qty,
                UnitPrice   = l.UnitCost,
                LineTotal   = l.Qty * l.UnitCost
            });
        }

        await SaveNewInvoiceAsync(invoice);

        var saved = await LoadInvoiceWithIncludes(invoice.Id);
        return saved is not null ? ToDto(saved) : null;
    }

    // ── Lifecycle: Delivered / Cancelled ────────────────────────────────────

    public async Task UpdateStatusOnDeliveryAsync(int? orderId, int? purchaseId)
    {
        var invoice = await FindByOrderOrPurchaseAsync(orderId, purchaseId);
        if (invoice is null) return;

        invoice.InvoiceStatusId = StatusIssued;
        invoice.IssueDate       = DateOnly.FromDateTime(DateTime.UtcNow);

        // Link all related transactions to this invoice
        if (orderId.HasValue)
        {
            var txns = await _db.Transactions.Where(t => t.OrderId == orderId).ToListAsync();
            foreach (var t in txns) t.InvoiceId = invoice.Id;
        }
        else if (purchaseId.HasValue)
        {
            var txns = await _db.Transactions.Where(t => t.PurchaseId == purchaseId).ToListAsync();
            foreach (var t in txns) t.InvoiceId = invoice.Id;
        }

        await _db.SaveChangesAsync();
    }

    public async Task CancelByOrderOrPurchaseAsync(int? orderId, int? purchaseId)
    {
        var invoice = await FindByOrderOrPurchaseAsync(orderId, purchaseId);
        if (invoice is null) return;

        invoice.InvoiceStatusId = StatusCancelled;
        await _db.SaveChangesAsync();
    }

    public async Task TryMarkPaidAsync(int invoiceId)
    {
        var invoice = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId);
        if (invoice is null || invoice.InvoiceStatusId == StatusPaid) return;

        var totalPaid = await _db.PaymentAllocations.AsNoTracking()
            .Where(a => a.InvoiceId == invoiceId && !a.Payment.IsReversed)
            .SumAsync(a => a.AllocatedAmount);

        if (totalPaid >= invoice.TotalAmount)
        {
            invoice.InvoiceStatusId = StatusPaid;
            await _db.SaveChangesAsync();
            if (invoice.CreatedByUserId.HasValue)
            {
                await _notification.TryCreateAsync(new CreateNotificationDto
                {
                    UserId = invoice.CreatedByUserId.Value,
                    Type = "invoice_paid",
                    Title = "Invoice Fully Paid",
                    Body = $"Invoice {invoice.InvoiceNumber} has been fully paid (PKR {invoice.TotalAmount:F2})",
                    EntityId = invoice.Id
                });
            }
        }
    }

    // ── Read ─────────────────────────────────────────────────────────────────

    public async Task<Response<InvoiceDetailDto>> GetByIdAsync(int id, int userId, bool isAdmin)
    {
        var invoice = await LoadInvoiceWithIncludes(id);
        if (invoice is null)
            return Response<InvoiceDetailDto>.ErrorResponse("Not found", $"Invoice '{id}' not found.");

        if (!isAdmin && invoice.CreatedByUserId != userId)
            return Response<InvoiceDetailDto>.ErrorResponse("Not found", $"Invoice '{id}' not found.");

        return Response<InvoiceDetailDto>.SuccessResponse(ToDetailDto(invoice), "Invoice fetched.");
    }

    public async Task<Response<PagedList<InvoiceDto>>> GetAllPaginatedAsync(int page, int pageSize, int userId, bool isAdmin, int maxPageSize = 100)
    {
        var query = InvoiceQueryWithIncludes().AsQueryable();
        if (!isAdmin)
            query = query.Where(i => i.CreatedByUserId == userId);

        query = query.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id);
        var paged = await PagedList<Invoice>.CreateAsync(query, page, pageSize, maxPageSize);
        var pagedList = new PagedList<InvoiceDto>(paged.Items.Select(i => ToDto(i)).ToList(), paged.Page, paged.PageSize, paged.TotalCount);
        return Response<PagedList<InvoiceDto>>.SuccessResponse(pagedList, "Invoices fetched.");
    }

    public async Task<Response<InvoiceSummaryDto>> GetSummaryAsync(int userId, bool isAdmin)
    {
        // DB-side aggregate — avoids loading every invoice with its full include graph just to sum two fields.
        var query = _db.Invoices.AsNoTracking().AsQueryable();
        if (!isAdmin)
            query = query.Where(i => i.CreatedByUserId == userId);

        var outstandingByInvoice = query
            .Where(i => i.InvoiceStatusId != StatusCancelled)
            .Select(i => new
            {
                i.PurchaseId,
                Outstanding = i.TotalAmount - (i.PaymentAllocations
                    .Where(a => !a.Payment.IsReversed)
                    .Sum(a => (decimal?)a.AllocatedAmount) ?? 0)
            });

        var totalReceivable = await outstandingByInvoice
            .Where(x => x.PurchaseId == null)
            .SumAsync(x => x.Outstanding);
        var totalPayable = await outstandingByInvoice
            .Where(x => x.PurchaseId != null)
            .SumAsync(x => x.Outstanding);
        var totalCount = await query.CountAsync();

        var summary = new InvoiceSummaryDto
        {
            TotalReceivable = totalReceivable,
            TotalPayable = totalPayable,
            TotalCount = totalCount,
        };
        return Response<InvoiceSummaryDto>.SuccessResponse(summary, "Invoice summary fetched.");
    }

    public async Task<Response<InvoiceByClientDto>> GetAllByClientIdAsync(int clientId, int userId, bool isAdmin)
    {
        var client = await _db.Clients.Include(c => c.ClientType).FirstOrDefaultAsync(c => c.Id == clientId);
        if (client is null)
            return Response<InvoiceByClientDto>.ErrorResponse("Not found", "Client not found.");

        var query = InvoiceQueryWithIncludes()
            .Where(i => i.ClientId == clientId)
            .AsQueryable();

        if (!isAdmin)
            query = query.Where(i => i.CreatedByUserId == userId);

        var invoices = await query
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync();

        var dtos           = invoices.Select(i => ToDto(i)).ToList();
        var totalPaid      = dtos.Sum(d => d.AmountPaid);
        var totalAmount    = dtos.Sum(d => d.TotalAmount);
        var outstanding    = totalAmount - totalPaid;
        var clientTypeName = client.ClientType?.Name ?? "Unknown";
        var direction      = client.ClientTypeId == 2 ? "Payable" : "Receivable";

        return Response<InvoiceByClientDto>.SuccessResponse(new InvoiceByClientDto
        {
            ClientId         = clientId,
            ClientName       = client.Name ?? string.Empty,
            ClientTypeName   = clientTypeName,
            Direction        = direction,
            TotalInvoiced    = totalAmount,
            TotalPaid        = totalPaid,
            TotalReceivable  = direction == "Receivable" ? outstanding : 0,
            TotalPayable     = direction == "Payable" ? outstanding : 0,
            Invoices         = dtos,
        }, "Client invoices fetched.");
    }

    public async Task<Response<List<InvoiceDto>>> GetFilteredAsync(
        int? statusId, int? clientId, DateOnly? dateFrom, DateOnly? dateTo, int userId, bool isAdmin)
    {
        var query = InvoiceQueryWithIncludes();

        if (!isAdmin)
            query = query.Where(i => i.CreatedByUserId == userId);

        if (statusId.HasValue)   query = query.Where(i => i.InvoiceStatusId == statusId.Value);
        if (clientId.HasValue)   query = query.Where(i => i.ClientId == clientId.Value);
        if (dateFrom.HasValue)   query = query.Where(i => i.CreatedAt >= dateFrom.Value);
        if (dateTo.HasValue)     query = query.Where(i => i.CreatedAt <= dateTo.Value);

        var result = await query.OrderByDescending(i => i.CreatedAt).ToListAsync();
        return Response<List<InvoiceDto>>.SuccessResponse(result.Select(i => ToDto(i)).ToList(), "Filtered invoices fetched.");
    }

    // ── Update / Delete ──────────────────────────────────────────────────────

    public async Task<Response<InvoiceDto>> UpdateByIdAsync(int id, UpdateInvoiceDto model)
    {
        var invoice = await _db.Invoices.Include(i => i.InvoiceLines).FirstOrDefaultAsync(i => i.Id == id);
        if (invoice is null)
            return Response<InvoiceDto>.ErrorResponse("Not found", $"Invoice '{id}' not found.");

        if (model.InvoiceStatusId.HasValue)
        {
            var wasIssued = invoice.InvoiceStatusId == StatusIssued;
            invoice.InvoiceStatusId = model.InvoiceStatusId.Value;
            if (model.InvoiceStatusId.Value == StatusIssued && invoice.IssueDate is null)
                invoice.IssueDate = DateOnly.FromDateTime(DateTime.UtcNow);
            if (model.InvoiceStatusId.Value == StatusIssued && !wasIssued && invoice.CreatedByUserId.HasValue)
            {
                await _notification.TryCreateAsync(new CreateNotificationDto
                {
                    UserId = invoice.CreatedByUserId.Value,
                    Type = "invoice_issued",
                    Title = "Invoice Issued",
                    Body = $"Invoice {invoice.InvoiceNumber} issued for PKR {invoice.TotalAmount:F2}",
                    EntityId = invoice.Id
                });
            }
        }
        if (model.DueDate.HasValue)         invoice.DueDate         = model.DueDate.Value;
        if (model.Notes is not null)        invoice.Notes           = model.Notes;
        if (model.TotalAmount.HasValue)     invoice.TotalAmount     = model.TotalAmount.Value;

        if (model.Lines is not null)
        {
            _db.InvoiceLines.RemoveRange(invoice.InvoiceLines);
            foreach (var l in model.Lines)
            {
                invoice.InvoiceLines.Add(new InvoiceLine
                {
                    ProductName = l.ProductName,
                    Qty         = l.Qty,
                    UnitPrice   = l.UnitPrice,
                    LineTotal   = l.Qty * l.UnitPrice
                });
            }
        }

        await _db.SaveChangesAsync();
        var saved = await LoadInvoiceWithIncludes(id);
        return Response<InvoiceDto>.SuccessResponse(ToDto(saved!), "Invoice updated.");
    }

    public async Task<Response> DeleteByIdAsync(int id)
    {
        var invoice = await _db.Invoices.Include(i => i.InvoiceLines).FirstOrDefaultAsync(i => i.Id == id);
        if (invoice is null)
            return Response.ErrorResponse("Not found", $"Invoice '{id}' not found.");

        if (invoice.InvoiceStatusId != StatusDraft)
            return Response.ErrorResponse("Validation failed", "Only Draft invoices can be deleted.");

        var oneYearAgo = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1));
        if (invoice.CreatedAt < oneYearAgo)
            return Response.ErrorResponse("Validation failed", "Invoice is older than 1 year and cannot be deleted.");

        _db.InvoiceLines.RemoveRange(invoice.InvoiceLines);
        _db.Invoices.Remove(invoice);
        await _db.SaveChangesAsync();

        return Response.SuccessResponse("Invoice deleted.");
    }

    // ── Private helpers ──────────────────────────────────────────────────────

    private async Task<Invoice?> FindByOrderOrPurchaseAsync(int? orderId, int? purchaseId)
    {
        if (orderId.HasValue)
            return await _db.Invoices.FirstOrDefaultAsync(i => i.OrderId == orderId);
        if (purchaseId.HasValue)
            return await _db.Invoices.FirstOrDefaultAsync(i => i.PurchaseId == purchaseId);
        return null;
    }

    /// <summary>
    /// Single source of truth for the standard Invoice include chain — was duplicated across a
    /// no-tracking list-query builder and a tracked single-load method. <paramref name="tracked"/>
    /// controls whether the result can be mutated and saved (needed by Create/Update call sites);
    /// <paramref name="includeTransactions"/> adds the linked-transactions chain (only needed by
    /// <see cref="LoadInvoiceWithIncludes"/> for <c>ToDetailDto</c>, not by list projections).
    /// </summary>
    private IQueryable<Invoice> InvoiceQueryWithIncludes(bool tracked = false, bool includeTransactions = false)
    {
        IQueryable<Invoice> query = tracked ? _db.Invoices : _db.Invoices.AsNoTracking();

        query = query
            .Include(i => i.Client).ThenInclude(c => c!.ClientType)
            .Include(i => i.InvoiceStatus)
            .Include(i => i.InvoiceLines)
            .Include(i => i.PaymentAllocations).ThenInclude(a => a.Payment)
            .Include(i => i.Order)
            .Include(i => i.Purchase);

        if (includeTransactions)
            query = query
                .Include(i => i.Transactions).ThenInclude(t => t.TransCategory)
                .Include(i => i.Transactions).ThenInclude(t => t.TransType);

        return query.AsSplitQuery();
    }

    private Task<Invoice?> LoadInvoiceWithIncludes(int id) =>
        InvoiceQueryWithIncludes(tracked: true, includeTransactions: true)
            .FirstOrDefaultAsync(i => i.Id == id);

    private static decimal ComputeAmountPaid(Invoice i) =>
        i.PaymentAllocations
            .Where(a => !a.Payment.IsReversed)
            .Sum(a => a.AllocatedAmount);

    private static string DeriveType(Invoice i) =>
        i.OrderId.HasValue ? "Order" : i.PurchaseId.HasValue ? "Purchase" : "Standalone";

    private static string DeriveDirection(Invoice i) =>
        i.PurchaseId.HasValue ? "Payable" : "Receivable"; // Order + Standalone = Receivable, Purchase = Payable

    private static InvoiceDto ToDto(Invoice i)
    {
        var paid = ComputeAmountPaid(i);
        return new InvoiceDto
        {
            Id              = i.Id,
            InvoiceNumber   = i.InvoiceNumber,
            OrderId         = i.OrderId,
            PurchaseId      = i.PurchaseId,
            BillNo          = i.Order?.BillNo ?? i.Purchase?.BillNo,
            ClientId        = i.ClientId ?? 0,
            ClientName      = i.Client?.Name ?? string.Empty,
            ClientTypeName  = i.Client?.ClientType?.Name ?? "Unknown",
            Direction       = DeriveDirection(i),
            Type            = DeriveType(i),
            InvoiceStatusId = i.InvoiceStatusId,
            StatusName      = i.InvoiceStatus?.Name ?? string.Empty,
            IssueDate       = i.IssueDate,
            IssueDateHijri  = i.IssueDateHijri,
            IssueDateHijriDisplay = HijriDateHelper.FormatForDisplay(i.IssueDateHijri),
            DueDate         = i.DueDate,
            DueDateHijri    = i.DueDateHijri,
            DueDateHijriDisplay = HijriDateHelper.FormatForDisplay(i.DueDateHijri),
            TotalAmount     = i.TotalAmount,
            AmountPaid      = paid,
            Outstanding     = i.TotalAmount - paid,
            Notes           = i.Notes,
            CreatedAt       = i.CreatedAt,
        };
    }

    private static InvoiceDetailDto ToDetailDto(Invoice i)
    {
        var dto  = ToDto(i);
        return new InvoiceDetailDto
        {
            Id              = dto.Id,
            InvoiceNumber   = dto.InvoiceNumber,
            OrderId         = dto.OrderId,
            PurchaseId      = dto.PurchaseId,
            BillNo          = dto.BillNo,
            ClientId        = dto.ClientId,
            ClientName      = dto.ClientName,
            ClientTypeName  = dto.ClientTypeName,
            Direction       = dto.Direction,
            Type            = dto.Type,
            InvoiceStatusId = dto.InvoiceStatusId,
            StatusName      = dto.StatusName,
            IssueDate       = dto.IssueDate,
            DueDate         = dto.DueDate,
            TotalAmount     = dto.TotalAmount,
            AmountPaid      = dto.AmountPaid,
            Outstanding     = dto.Outstanding,
            Notes           = dto.Notes,
            CreatedAt       = dto.CreatedAt,
            Lines = i.InvoiceLines.Select(l => new InvoiceLineDto
            {
                Id          = l.Id,
                ProductName = l.ProductName,
                Qty         = l.Qty,
                UnitPrice   = l.UnitPrice,
                LineTotal   = l.LineTotal,
            }).ToList(),
            LinkedTransactions = i.Transactions
                .OrderBy(t => t.TransDate)
                .Select(t => new InvoiceTransactionSummary
                {
                    TransactionId = t.Id,
                    TransDate     = t.TransDate,
                    CategoryName  = t.TransCategory?.Name ?? string.Empty,
                    TypeName      = t.TransType?.Name ?? string.Empty,
                    Amount        = t.Amount,
                }).ToList(),
        };
    }
}
