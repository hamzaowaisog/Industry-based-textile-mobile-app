using HamzaTex.Api.Data;
using HamzaTex.Api.Entities;
using HamzaTex.Api.Helpers;
using HamzaTex.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HamzaTex.Api.Services;

/// <summary>
/// Stock movement recording and query. MovementSource drives MovementType automatically:
/// Purchase (1) → In (1), Sale (2) → Out (2), Manual (3) → caller supplies MovementType.
/// All product quantity and weighted average recalculation lives here — never duplicate this logic in other services.
/// </summary>
public interface IStockMovementsService
{
    /// <summary>Record a stock movement. Recalculates product Quantity, AverageCost, and AveragePrice automatically.</summary>
    Task<Response<StockMovementsDto>> CreateAsync(CreateStockMovementsDto model, int userId);
    /// <summary>Get a single stock movement by ID, scoped to the user's products.</summary>
    Task<Response<StockMovementsDto>> GetByIdAsync(int id, int userId);
    /// <summary>Get all stock movements for the user's products, ordered by date descending.</summary>
    Task<Response<List<StockMovementsDto>>> GetAllAsync(int userId);
    /// <summary>Get paginated stock movements for the user's products.</summary>
    /// <summary>Get paginated stock movements. Admin sees all; non-admins see only movements for their own products.</summary>
    Task<Response<PagedList<StockMovementsDto>>> GetAllPaginatedAsync(int page, int pageSize, int userId, bool isAdmin);
    /// <summary>Get aggregate in/out quantity totals across the full matching stock movement history. Admin sees all; non-admins see only movements for their own products.</summary>
    Task<Response<StockMovementsSummaryDto>> GetSummaryAsync(int userId, bool isAdmin);
    /// <summary>Filter stock movements by product, type, source, and/or date range.</summary>
    Task<Response<List<StockMovementsDto>>> GetFilteredAsync(
        int? productId,
        int? movementTypeId,
        int? movementSourceId,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        int userId);
    /// <summary>Get all stock movements for a specific product, ordered by date descending (most recent first). Admin sees all; Staff scoped to their products.</summary>
    Task<Response<List<StockMovementsDto>>> GetByProductIdAsync(int productId, int userId, bool isAdmin);
    /// <summary>Update a Manual movement and replay all movements for the product to keep stock qty and weighted averages consistent. Purchase/Sale-originated movements cannot be edited directly.</summary>
    Task<Response<StockMovementsDto>> UpdateByIdAsync(int id, UpdateStockMovementsDto model, int userId);
    /// <summary>Delete a Manual movement and replay remaining movements to keep stock qty and weighted averages consistent. Purchase/Sale-originated movements cannot be deleted directly.</summary>
    Task<Response> DeleteByIdAsync(int id, int userId);
}

public class StockMovementsService : IStockMovementsService
{
    private const int MovementSourceManual = 3;

    private readonly ApplicationDbContext _dbContext;
    private readonly INotificationService _notification;

    public StockMovementsService(ApplicationDbContext dbContext, INotificationService notification)
    {
        _dbContext = dbContext;
        _notification = notification;
    }

    public async Task<Response<StockMovementsDto>> CreateAsync(CreateStockMovementsDto model, int userId)
    {
        if (string.IsNullOrWhiteSpace(model.MovementDateHijri))
        {
            var hijriOffset = await _dbContext.GetHijriOffsetAsync();
            model.MovementDateHijri = HijriDateHelper.ToHijriString(model.MovementDate, hijriOffset);
        }

        // If a transaction is already active (e.g. called from OrderService), participate in it.
        // Otherwise own the transaction ourselves.
        var ownTransaction = _dbContext.Database.CurrentTransaction == null;
        await using var transaction = ownTransaction
            ? await _dbContext.Database.BeginTransactionAsync()
            : null;
        try
        {
            // ── Derive MovementType from MovementSource ───────────────────────
            // Purchase (1) → always In (1); Sale (2) → always Out (2)
            // Manual (3) → caller must supply MovementType explicitly
            int resolvedMovementType;
            switch (model.MovementSource)
            {
                case 1: // Purchase
                    resolvedMovementType = 1; // In
                    break;
                case 2: // Sale
                    resolvedMovementType = 2; // Out
                    break;
                case 3: // Manual
                    if (model.MovementType is null)
                    {
                        if (ownTransaction) await transaction!.RollbackAsync();
                        return Response<StockMovementsDto>.ErrorResponse("Validation failed",
                            "MovementType is required for Manual movements. Use 1 (In), 2 (Out), or 3 (Adjustment).");
                    }
                    resolvedMovementType = model.MovementType.Value;
                    break;
                default:
                    if (ownTransaction) await transaction!.RollbackAsync();
                    return Response<StockMovementsDto>.ErrorResponse("Invalid movement source",
                        "MovementSource must be 1 (Purchase), 2 (Sale), or 3 (Manual).");
            }

            var productData = await LockProductAsync(model.ProductId);
            if (productData is null)
            {
                if (ownTransaction) await transaction!.RollbackAsync();
                return Response<StockMovementsDto>.ErrorResponse("Product not found");
            }

            var unitCost = (model.UnitCost is null || model.UnitCost == 0)
                ? (productData.DefaultCost ?? 0)
                : model.UnitCost.Value;
            var unitPrice = (model.UnitPrice is null || model.UnitPrice == 0)
                ? (productData.DefaultPrice ?? 0)
                : model.UnitPrice.Value;

            decimal? snapshotAvgCost = null;
            decimal? snapshotAvgPrice = null;

            int? dimension = model.AverageDimensionOverride;
            if (dimension is null)
                dimension = resolvedMovementType == 1 ? StockAverageDimension.Cost
                          : resolvedMovementType == 2 ? StockAverageDimension.Price
                          : (int?)null;

            decimal qtyBefore = productData.Quantity ?? 0;
            decimal stockDelta = resolvedMovementType == 1 ? model.Qty
                               : resolvedMovementType == 2 ? -model.Qty
                               : 0m;
            if (stockDelta < 0 && model.Qty > qtyBefore)
            {
                if (ownTransaction) await transaction!.RollbackAsync();
                var unitName = await _dbContext.Units.Where(u => u.Id == productData.UnitId)
                    .Select(u => u.Name).FirstOrDefaultAsync();
                return Response<StockMovementsDto>.ErrorResponse("Insufficient stock",
                    $"Available: {qtyBefore} {unitName}, Requested: {model.Qty} {unitName}");
            }
            decimal qtyAfter = qtyBefore + stockDelta;
            productData.Quantity = qtyAfter;

            // ── Average recalculation + lifetime totals (driven by dimension) ──
            decimal contribution = stockDelta; // signed qty entering/leaving the pool
            if (dimension == StockAverageDimension.Cost)
            {
                var totalPurchasedBefore = productData.TotalQuantityPurchased ?? 0;
                productData.TotalQuantityPurchased = totalPurchasedBefore + contribution;
                var totalPurchasedAfter = productData.TotalQuantityPurchased ?? 0;

                var prevAvgCost = productData.AverageCost ?? productData.DefaultCost ?? 0;
                var newAvgCost = totalPurchasedAfter > 0
                    ? (totalPurchasedBefore * prevAvgCost + contribution * unitCost) / totalPurchasedAfter
                    : 0m; // pool empty — no net purchases, reset to zero

                productData.AverageCost = newAvgCost;
                if (contribution != 0)
                    productData.CostChangeCount = Math.Max(0, productData.CostChangeCount + (contribution > 0 ? 1 : -1));
                snapshotAvgCost = newAvgCost;
                snapshotAvgPrice = productData.AveragePrice ?? productData.DefaultPrice ?? 0;
            }
            else if (dimension == StockAverageDimension.Price)
            {
                decimal soldDelta = -contribution;
                var totalSoldBefore = productData.TotalQuantitySold ?? 0;
                var totalSoldNow = totalSoldBefore + soldDelta;
                productData.TotalQuantitySold = totalSoldNow;

                var prevAvgPrice = productData.AveragePrice ?? productData.DefaultPrice ?? 0;
                var newAvgPrice = totalSoldNow > 0
                    ? (totalSoldBefore * prevAvgPrice + soldDelta * unitPrice) / totalSoldNow
                    : 0m; // pool empty — no net sales, reset to zero

                productData.AveragePrice = newAvgPrice;
                if (soldDelta != 0)
                    productData.PriceChangeCount = Math.Max(0, productData.PriceChangeCount + (soldDelta > 0 ? 1 : -1));
                snapshotAvgPrice = newAvgPrice;
                snapshotAvgCost = productData.AverageCost ?? productData.DefaultCost ?? 0;
            }
            // dimension == null (Adjustment with no override) — recorded for audit, no qty or average change
            // productData is the tracked, row-locked entity — the SaveChanges below persists its changes.

            var entity = ToEntity(model, resolvedMovementType, unitCost, unitPrice, snapshotAvgCost, snapshotAvgPrice);
            await _dbContext.StockMovements.AddAsync(entity);
            await _dbContext.SaveChangesAsync();
            if (ownTransaction) await transaction!.CommitAsync();

            // Reload with navigation properties so names are populated in the response
            var saved = await _dbContext.StockMovements
                .Include(sm => sm.Product)
                    .ThenInclude(p => p!.Unit)
                .Include(sm => sm.MovementType)
                .Include(sm => sm.MovementSource)
                .FirstAsync(sm => sm.Id == entity.Id);

            var sourceLabel = model.MovementSource == 1 ? "Purchase" : model.MovementSource == 2 ? "Sale" : "Manual";
            var typeLabel   = resolvedMovementType == 1 ? "In" : resolvedMovementType == 2 ? "Out" : "Adjustment";

            if (!model.SuppressNotification)
            {
                var unitName = saved.Product?.Unit?.Name ?? "";
                var (notifType, notifTitle) = model.MovementSource switch
                {
                    1 => ("stock_movement_in", "Stock In (Purchase)"),
                    2 => ("stock_movement_out", "Stock Out (Sale)"),
                    _ => ("stock_movement_created", "Stock Movement Recorded"),
                };
                await _notification.TryCreateAsync(new CreateNotificationDto
                {
                    UserId = userId,
                    Type = notifType,
                    Title = notifTitle,
                    Body = $"{saved.Product?.Name ?? "Product"} — {model.Qty} {unitName} ({typeLabel})",
                    EntityId = saved.Id
                });
            }

            // Low stock alert — only for Out movements after commit
            if (resolvedMovementType == 2 && productData.ReorderLevel.HasValue && productData.ReorderLevel > 0)
            {
                var newQty = productData.Quantity ?? 0;
                if (newQty <= productData.ReorderLevel.Value)
                {
                    await _notification.TryCreateAsync(new CreateNotificationDto
                    {
                        UserId = userId,
                        Type = "low_stock",
                        Title = "Low Stock Alert",
                        Body = $"{productData.Name ?? "Product"} is below reorder level ({newQty} remaining)",
                        EntityId = model.ProductId
                    });
                }
            }
            return Response<StockMovementsDto>.SuccessResponse(
                ToDto(saved),
                $"Stock movement recorded: {sourceLabel} → {typeLabel}.");
        }
        catch
        {
            if (ownTransaction && transaction != null) await transaction.RollbackAsync();
            throw;
        }
    }

    /// <summary>
    /// Locks the product row and returns its latest committed values, so concurrent movements on the same
    /// product run one after another instead of overwriting each other's Quantity / averages.
    /// Must run inside a transaction: the lock is held until it ends.
    /// </summary>
    private async Task<Product?> LockProductAsync(int productId)
    {
        // The UPDATE takes the row lock. It must change a value: under REPEATABLE READ, MySQL shows a
        // transaction the latest version of a row only once that transaction has modified it.
        var locked = await _dbContext.Products
            .Where(p => p.Id == productId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Version, p => p.Version + 1));
        if (locked == 0) return null;

        // A tracked instance (e.g. loaded via Order.OrderLines.Product) may be stale, and a query would not refresh it.
        var tracked = _dbContext.Products.Local.FindEntry(productId);
        if (tracked is null) return await _dbContext.Products.FirstAsync(p => p.Id == productId);

        await tracked.ReloadAsync();
        return tracked.Entity;
    }

    public async Task<Response<StockMovementsDto>> GetByIdAsync(int id, int userId)
    {
        var movement = await ActiveStockMovementsQuery()
            .FirstOrDefaultAsync(sm => sm.Id == id);

        if (movement is null)
            return Response<StockMovementsDto>.ErrorResponse("Not found", "Stock movement not found.");

        return Response<StockMovementsDto>.SuccessResponse(ToDto(movement), "Stock movement fetched successfully.");
    }

    public async Task<Response<List<StockMovementsDto>>> GetAllAsync(int userId)
    {
        var movements = await ActiveStockMovementsQuery()
            .OrderByDescending(sm => sm.MovementDate)
            .ToListAsync();

        var dtos = movements.Select(ToDto).ToList();
        return Response<List<StockMovementsDto>>.SuccessResponse(dtos, "Stock movements fetched successfully.");
    }

    public async Task<Response<PagedList<StockMovementsDto>>> GetAllPaginatedAsync(int page, int pageSize, int userId, bool isAdmin)
    {
        var query = ActiveStockMovementsQuery()
            .OrderByDescending(sm => sm.MovementDate).ThenByDescending(sm => sm.Id);

        var pagedList = await PagedList<StockMovementsDto>.CreateAsync(query.Select(sm => ToDto(sm)), page, pageSize);
        return Response<PagedList<StockMovementsDto>>.SuccessResponse(pagedList, "Stock movements fetched successfully.");
    }

    public async Task<Response<StockMovementsSummaryDto>> GetSummaryAsync(int userId, bool isAdmin)
    {
        // Exclude movements whose product was deleted (ProductId set null by FK).
        var query = _dbContext.StockMovements
            .AsNoTracking()
            .Include(sm => sm.Product)
                .ThenInclude(p => p!.Unit)
            .Where(sm => sm.ProductId != null);

        var inGroups = await query
            .Where(sm => sm.MovementTypeId == 1)
            .GroupBy(sm => sm.Product!.Unit!.Name)
            .Select(g => new { UnitName = g.Key, Total = g.Sum(sm => sm.Qty ?? 0) })
            .ToListAsync();

        var outGroups = await query
            .Where(sm => sm.MovementTypeId == 2)
            .GroupBy(sm => sm.Product!.Unit!.Name)
            .Select(g => new { UnitName = g.Key, Total = g.Sum(sm => sm.Qty ?? 0) })
            .ToListAsync();
        var inNamedUnits = inGroups.Where(g => g.UnitName != null).ToList();
        var outNamedUnits = outGroups.Where(g => g.UnitName != null).ToList();

        var summary = new StockMovementsSummaryDto
        {
            TotalIn = inGroups.Sum(g => g.Total),
            TotalOut = outGroups.Sum(g => g.Total),
            TotalInUnitLabel = inNamedUnits.Count == 1 ? inNamedUnits[0].UnitName : null,
            TotalOutUnitLabel = outNamedUnits.Count == 1 ? outNamedUnits[0].UnitName : null,
        };

        return Response<StockMovementsSummaryDto>.SuccessResponse(summary, "Stock movement summary fetched successfully.");
    }

    public async Task<Response<List<StockMovementsDto>>> GetFilteredAsync(
        int? productId,
        int? movementTypeId,
        int? movementSourceId,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        int userId)
    {
        var query = ActiveStockMovementsQuery();

        if (productId.HasValue)
            query = query.Where(sm => sm.ProductId == productId.Value);

        if (movementTypeId.HasValue)
            query = query.Where(sm => sm.MovementTypeId == movementTypeId.Value);

        if (movementSourceId.HasValue)
            query = query.Where(sm => sm.MovementSourceId == movementSourceId.Value);

        if (dateFrom.HasValue)
            query = query.Where(sm => sm.MovementDate >= dateFrom.Value);

        if (dateTo.HasValue)
            query = query.Where(sm => sm.MovementDate <= dateTo.Value);

        var movements = await query
            .OrderByDescending(sm => sm.MovementDate)
            .ToListAsync();

        var dtos = movements.Select(ToDto).ToList();
        return Response<List<StockMovementsDto>>.SuccessResponse(dtos, "Filtered stock movements fetched successfully.");
    }

    public async Task<Response<List<StockMovementsDto>>> GetByProductIdAsync(int productId, int userId, bool isAdmin)
    {
        var movements = await ActiveStockMovementsQuery()
            .Where(sm => sm.ProductId == productId)
            .OrderByDescending(sm => sm.MovementDate)
            .ToListAsync();

        var dtos = movements.Select(ToDto).ToList();
        return Response<List<StockMovementsDto>>.SuccessResponse(dtos, "Product stock movements fetched successfully.");
    }

    public async Task<Response<StockMovementsDto>> UpdateByIdAsync(int id, UpdateStockMovementsDto model, int userId)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync();
        try
        {
            // Derive MovementType from MovementSource (same rule as Create)
            int resolvedMovementType;
            switch (model.MovementSource)
            {
                case 1: resolvedMovementType = 1; break; // Purchase → In
                case 2: resolvedMovementType = 2; break; // Sale → Out
                case 3:
                    if (model.MovementType is null)
                        return Response<StockMovementsDto>.ErrorResponse("Validation failed",
                            "MovementType is required for Manual movements. Use 1 (In), 2 (Out), or 3 (Adjustment).");
                    resolvedMovementType = model.MovementType.Value;
                    break;
                default:
                    return Response<StockMovementsDto>.ErrorResponse("Invalid movement source",
                        "MovementSource must be 1 (Purchase), 2 (Sale), or 3 (Manual).");
            }

            var movement = await _dbContext.StockMovements
                .Include(sm => sm.Product).ThenInclude(p => p!.Unit)
                .Include(sm => sm.MovementType)
                .Include(sm => sm.MovementSource)
                .FirstOrDefaultAsync(sm => sm.Id == id);

            if (movement is null)
                return Response<StockMovementsDto>.ErrorResponse("Not found", "Stock movement not found.");

            if (movement.ProductId is null || movement.Product is null)
            {
                await transaction.RollbackAsync();
                return Response<StockMovementsDto>.ErrorResponse("Not found",
                    "Stock movement is linked to a deleted product and cannot be modified.");
            }

            if (movement.MovementSourceId != MovementSourceManual || model.MovementSource != MovementSourceManual)
            {
                await transaction.RollbackAsync();
                return Response<StockMovementsDto>.ErrorResponse("Cannot modify this movement",
                    "Only Manual movements can be edited directly. Purchase and Sale movements are controlled by their parent document.");
            }

            var effectiveMovementDate = model.MovementDate ?? movement.MovementDate;
            var productId = movement.ProductId!.Value;

            // ── Full replay: fetch all movements for this product fresh (no tracking)
            // so the replay is independent of EF Core tracking state.
            var allMovements = await _dbContext.StockMovements
                .AsNoTracking()
                .Where(sm => sm.ProductId == productId)
                .OrderBy(sm => sm.MovementDate)
                .ThenBy(sm => sm.Id)
                .ToListAsync();

            // Inject the new values for the movement being edited into the replay set,
            // then re-sort in case MovementDate changed.
            var idx = allMovements.FindIndex(sm => sm.Id == id);
            if (idx >= 0)
            {
                allMovements[idx].MovementTypeId   = resolvedMovementType;
                allMovements[idx].MovementSourceId = model.MovementSource;
                allMovements[idx].Qty              = model.Qty;
                allMovements[idx].UnitCost         = model.UnitCost;
                allMovements[idx].UnitPrice        = model.UnitPrice;
                allMovements[idx].MovementDate     = effectiveMovementDate;
                allMovements = [.. allMovements.OrderBy(sm => sm.MovementDate).ThenBy(sm => sm.Id)];
            }

            // Apply the edits to the tracked movement record
            movement.ProductId        = model.ProductId;
            movement.MovementSourceId = model.MovementSource;
            movement.MovementTypeId   = resolvedMovementType;
            movement.Qty              = model.Qty;
            movement.UnitCost         = model.UnitCost;
            movement.UnitPrice        = model.UnitPrice;
            movement.MovementDate     = effectiveMovementDate;

            var replay = RecalculateProductFromMovements(allMovements);

            // Copy snapshot values from the replay copy back to the tracked movement
            var replayedMovement = allMovements.FirstOrDefault(sm => sm.Id == id);
            if (replayedMovement is not null)
            {
                movement.AverageCostAtMovement  = replayedMovement.AverageCostAtMovement;
                movement.AveragePriceAtMovement = replayedMovement.AveragePriceAtMovement;
            }

            // Update the product with replayed totals
            var product = await _dbContext.Products.FirstAsync(p => p.Id == productId);
            ApplyReplayToProduct(product, replay);

            await _dbContext.SaveChangesAsync();
            await transaction.CommitAsync();

            await _dbContext.Entry(movement).Reference(sm => sm.MovementType).LoadAsync();
            await _dbContext.Entry(movement).Reference(sm => sm.MovementSource).LoadAsync();
            await _dbContext.Entry(movement).Reference(sm => sm.Product).LoadAsync();
            if (movement.Product is not null)
                await _dbContext.Entry(movement.Product).Reference(p => p.Unit).LoadAsync();

            return Response<StockMovementsDto>.SuccessResponse(ToDto(movement), "Stock movement updated and product stats recalculated.");
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<Response> DeleteByIdAsync(int id, int userId)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync();
        try
        {
            var movement = await _dbContext.StockMovements
                .Include(sm => sm.Product)
                .FirstOrDefaultAsync(sm => sm.Id == id);

            if (movement is null)
                return Response.ErrorResponse("Not found", "Stock movement not found.");

            if (movement.ProductId is null)
            {
                // Orphan left after product delete — remove the row; nothing to replay.
                _dbContext.StockMovements.Remove(movement);
                await _dbContext.SaveChangesAsync();
                await transaction.CommitAsync();
                return Response.SuccessResponse("Orphan stock movement deleted.");
            }

            if (movement.MovementSourceId != MovementSourceManual)
            {
                await transaction.RollbackAsync();
                return Response.ErrorResponse("Cannot delete this movement",
                    "Only Manual movements can be deleted directly. Purchase and Sale movements are controlled by their parent document.");
            }

            var productId = movement.ProductId!.Value;

            _dbContext.StockMovements.Remove(movement);
            await _dbContext.SaveChangesAsync();

            var remainingMovements = await _dbContext.StockMovements
                .AsNoTracking()
                .Where(sm => sm.ProductId == productId)
                .OrderBy(sm => sm.MovementDate)
                .ThenBy(sm => sm.Id)
                .ToListAsync();

            var replay = RecalculateProductFromMovements(remainingMovements);

            var product = await _dbContext.Products.FirstAsync(p => p.Id == productId);
            ApplyReplayToProduct(product, replay);

            await _dbContext.SaveChangesAsync();
            await transaction.CommitAsync();

            return Response.SuccessResponse("Stock movement deleted and product stats recalculated.");
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    // ── Replay helper ────────────────────────────────────────────────────────
    // Recomputes Quantity, weighted averages, lifetime totals, and change counts
    // from a chronologically ordered movement history. Also stamps each movement's
    // AverageCostAtMovement/AveragePriceAtMovement snapshot in place. Shared by
    // UpdateByIdAsync (edited movement injected into the set) and DeleteByIdAsync
    // (removed movement excluded from the set) so both stay consistent.
    private static ProductReplayTotals RecalculateProductFromMovements(List<StockMovement> movements)
    {
        decimal currentQty     = 0;
        decimal avgCost        = 0;
        decimal avgPrice       = 0;
        decimal totalPurchased = 0;
        decimal totalSold      = 0;
        int     costChanges    = 0;
        int     priceChanges   = 0;

        foreach (var sm in movements)
        {
            var qty       = sm.Qty ?? 0;
            var unitCost  = sm.UnitCost ?? 0;
            var unitPrice = sm.UnitPrice ?? 0;

            decimal stockDelta = sm.MovementTypeId == 1 ? qty
                               : sm.MovementTypeId == 2 ? -qty
                               : 0m;
            currentQty += stockDelta;
            decimal contribution = stockDelta;

            int? dim = sm.AverageDimensionOverride
                    ?? (sm.MovementTypeId == 1 ? StockAverageDimension.Cost
                      : sm.MovementTypeId == 2 ? StockAverageDimension.Price
                      : (int?)null);

            if (dim == StockAverageDimension.Cost)
            {
                var purchasedBefore = totalPurchased;
                totalPurchased += contribution;
                avgCost = totalPurchased > 0
                    ? (purchasedBefore * avgCost + contribution * unitCost) / totalPurchased
                    : 0m;
                if (qty != 0) costChanges += contribution > 0 ? 1 : -1;
                sm.AverageCostAtMovement  = avgCost;
                sm.AveragePriceAtMovement = avgPrice > 0 ? avgPrice : null;
            }
            else if (dim == StockAverageDimension.Price)
            {
                decimal soldDelta       = -contribution;
                var totalSoldBefore     = totalSold;
                totalSold              += soldDelta;
                avgPrice = totalSold > 0
                    ? (totalSoldBefore * avgPrice + soldDelta * unitPrice) / totalSold
                    : 0m;
                if (qty != 0) priceChanges += soldDelta > 0 ? 1 : -1;
                sm.AverageCostAtMovement  = avgCost > 0 ? avgCost : null;
                sm.AveragePriceAtMovement = avgPrice;
            }
        }

        return new ProductReplayTotals(
            currentQty, avgCost, avgPrice, totalPurchased, totalSold,
            Math.Max(0, costChanges), Math.Max(0, priceChanges));
    }

    private static void ApplyReplayToProduct(Product product, ProductReplayTotals replay)
    {
        product.Quantity               = replay.Quantity;
        product.AverageCost            = replay.AverageCost > 0 ? replay.AverageCost : null;
        product.AveragePrice           = replay.AveragePrice > 0 ? replay.AveragePrice : null;
        product.TotalQuantityPurchased = replay.TotalPurchased;
        product.TotalQuantitySold      = replay.TotalSold;
        product.CostChangeCount        = replay.CostChangeCount;
        product.PriceChangeCount       = replay.PriceChangeCount;
    }

    private readonly record struct ProductReplayTotals(
        decimal Quantity,
        decimal AverageCost,
        decimal AveragePrice,
        decimal TotalPurchased,
        decimal TotalSold,
        int CostChangeCount,
        int PriceChangeCount);

    // ── Mapping helpers ──────────────────────────────────────────────────────

    /// <summary>Stock movements linked to an existing product only — excludes orphans left after product delete (FK SetNull).</summary>
    private IQueryable<StockMovement> ActiveStockMovementsQuery() =>
        _dbContext.StockMovements
            .AsNoTracking()
            .Include(sm => sm.Product)
                .ThenInclude(p => p!.Unit)
            .Include(sm => sm.MovementType)
            .Include(sm => sm.MovementSource)
            .Where(sm => sm.ProductId != null);

    private static StockMovementsDto ToDto(StockMovement entity) => new()
    {
        Id = entity.Id,
        ProductId = entity.ProductId ?? 0,
        ProductName = entity.Product?.Name,
        UnitId = entity.Product?.UnitId ?? 0,
        UnitName = entity.Product?.Unit?.Name,
        MovementSource = entity.MovementSourceId ?? 0,
        MovementSourceName = entity.MovementSource?.Name,
        MovementType = entity.MovementTypeId ?? 0,
        MovementTypeName = entity.MovementType?.Name,
        Qty = entity.Qty ?? 0,
        UnitCost = entity.UnitCost,
        UnitPrice = entity.UnitPrice,
        AverageCostAtMovement = entity.AverageCostAtMovement,
        AveragePriceAtMovement = entity.AveragePriceAtMovement,
        CurrentAverageCost = entity.Product?.AverageCost,
        CurrentAveragePrice = entity.Product?.AveragePrice,
        MovementDate = entity.MovementDate,
        MovementDateHijri = entity.MovementDateHijri,
        MovementDateHijriDisplay = HijriDateHelper.FormatForDisplay(entity.MovementDateHijri)
    };

    private static StockMovement ToEntity(
        CreateStockMovementsDto model,
        int resolvedMovementType,
        decimal unitCost,
        decimal unitPrice,
        decimal? snapshotAvgCost,
        decimal? snapshotAvgPrice) => new()
    {
        ProductId = model.ProductId,
        MovementSourceId = model.MovementSource,
        MovementTypeId = resolvedMovementType,
        Qty = model.Qty,
        UnitCost = unitCost,
        UnitPrice = unitPrice,
        AverageCostAtMovement = snapshotAvgCost,
        AveragePriceAtMovement = snapshotAvgPrice,
        MovementDate = model.MovementDate,
        MovementDateHijri = model.MovementDateHijri,
        AverageDimensionOverride = model.AverageDimensionOverride
    };
}
