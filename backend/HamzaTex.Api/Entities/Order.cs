using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace HamzaTex.Api.Entities;

[Index(nameof(PaymentTypeId), Name = "IX_orders_payment_type_id")]
[Index(nameof(OrderDate), Name = "IX_orders_order_date")]
[Index(nameof(ClientId), nameof(OrderDate), Name = "IX_orders_client_date")]
[Index(nameof(StatusId), nameof(OrderDate), Name = "IX_orders_status_date")]
[Index(nameof(UserId), nameof(OrderDate), Name = "IX_orders_user_date")]
public partial class Order
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public int? ClientId { get; set; }

    public int? UserId { get; set; }

    public int? StatusId { get; set; }
    
    public int? PaymentTypeId { get; set; }

    public DateOnly OrderDate { get; set; }

    /// <summary>Hijri equivalent of OrderDate, "yyyy-MM-dd" in Hijri terms. Computed at create time or supplied manually; never recalculated on update.</summary>
    public string? OrderDateHijri { get; set; }

    public string? Notes { get; set; }

    [MaxLength(50)]
    public string? BillNo { get; set; }

    public DateOnly? CreatedAt { get; set; }

    /// <summary>Concurrency token, bumped on every save. A save based on an older version is rejected.</summary>
    public int Version { get; set; }

    public virtual Client? Client { get; set; }
    public virtual OrderStatus? Status { get; set; }
    public virtual PaymentType? PaymentType { get; set; }

    public virtual ICollection<OrderLine> OrderLines { get; set; } = new List<OrderLine>();

    public virtual ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();

    public virtual ICollection<PaymentAllocation> PaymentAllocations { get; set; } = new List<PaymentAllocation>();
}
