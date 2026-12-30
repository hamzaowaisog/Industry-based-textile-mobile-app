using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace HamzaTex.Api.Entities;

[Index(nameof(Sku), IsUnique = true, Name = "products_sku_key")]
[Index(nameof(Name), Name = "IX_products_name")]
[Index(nameof(IsActive), Name = "IX_products_is_active")]
[Index(nameof(IsActive), nameof(Name), Name = "IX_products_is_active_name")]
public partial class Product
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string Sku { get; set; } = null!;

    public int UnitId { get; set; }

    public virtual Unit Unit { get; set; } = null!;

    public decimal? DefaultCost { get; set; }

    public decimal? DefaultPrice { get; set; }

    public decimal? Quantity { get; set; }

    public decimal? AverageCost { get; set; }

    public decimal? AveragePrice { get; set; }

    public int CostChangeCount { get; set; }

    public int PriceChangeCount { get; set; }
    
    public decimal? TotalQuantityPurchased { get; set; }
    
    public decimal? TotalQuantitySold { get; set; }

    public int? ReorderLevel { get; set; }

    public bool? IsActive { get; set; }

    public DateOnly? CreatedAt { get; set; }

    /// <summary>Concurrency token, bumped on every save. A save based on an older version is rejected.</summary>
    public int Version { get; set; }

    public virtual ICollection<OrderLine> OrderLines { get; set; } = new List<OrderLine>();

    public virtual ICollection<PurchaseLine> PurchaseLines { get; set; } = new List<PurchaseLine>();

    public virtual ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();

    public virtual ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
    
    public virtual ICollection<ProductUser> ProductUsers { get; set; } = new List<ProductUser>();
}
