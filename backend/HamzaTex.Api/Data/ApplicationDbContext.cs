using HamzaTex.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace HamzaTex.Api.Data;

public partial class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole<int>, int>
{
    public ApplicationDbContext()
    {
    }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Client> Clients { get; set; }

    public virtual DbSet<ClientType> ClientTypes { get; set; }

    public new virtual DbSet<UserRole> UserRoles { get; set; }

    public virtual DbSet<ExpenseType> ExpenseTypes { get; set; }

    public virtual DbSet<MovementSource> MovementSources { get; set; }
    
    public virtual DbSet<MovementType> MovementTypes { get; set; }

    public virtual DbSet<OrderStatus> OrderStatuses { get; set; }

    public virtual DbSet<PurchaseStatus> PurchaseStatuses { get; set; }

    public virtual DbSet<PaymentDirection> PaymentDirections { get; set; }

    public virtual DbSet<PaymentType> PaymentTypes { get; set; }

    public virtual DbSet<TransCategory> TransCategories { get; set; }

    public virtual DbSet<TransMode> TransModes { get; set; }

    public virtual DbSet<TransType> TransTypes { get; set; }

    public virtual DbSet<Expense> Expenses { get; set; }

    public virtual DbSet<Order> Orders { get; set; }

    public virtual DbSet<OrderLine> OrderLines { get; set; }

    public virtual DbSet<Payment> Payments { get; set; }

    public virtual DbSet<PaymentAllocation> PaymentAllocations { get; set; }

    public virtual DbSet<InvoiceStatus> InvoiceStatuses { get; set; }

    public virtual DbSet<Invoice> Invoices { get; set; }

    public virtual DbSet<InvoiceLine> InvoiceLines { get; set; }

    public virtual DbSet<Product> Products { get; set; }

    public virtual DbSet<Purchase> Purchases { get; set; }

    public virtual DbSet<PurchaseLine> PurchaseLines { get; set; }

    public virtual DbSet<StockMovement> StockMovements { get; set; }

    public virtual DbSet<Transaction> Transactions { get; set; }

    public virtual DbSet<RefreshToken> RefreshTokens { get; set; }

    public virtual DbSet<VClientBalance> VClientBalances { get; set; }

    public virtual DbSet<VMonthlyProfitLoss> VMonthlyProfitLosses { get; set; }

    public virtual DbSet<VMonthlyCreditDebit> VMonthlyCreditDebits { get; set; }

    public virtual DbSet<VMonthlyProfitLossHijri> VMonthlyProfitLossesHijri { get; set; }

    public virtual DbSet<VMonthlyCreditDebitHijri> VMonthlyCreditDebitsHijri { get; set; }

    public virtual DbSet<ProductUser> ProductUsers { get; set; }
    public virtual DbSet<DeviceToken> DeviceTokens { get; set; }
    public virtual DbSet<PasswordResetOtp> PasswordResetOtps { get; set; }
    public virtual DbSet<EmailVerificationOtp> EmailVerificationOtps { get; set; }
    public virtual DbSet<Notification> Notifications { get; set; }
    public virtual DbSet<Unit> Units { get; set; }
    public virtual DbSet<SystemSetting> SystemSettings { get; set; } = null!;

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified))
        {
            if (entry.Properties.Any(p => p.Metadata.Name == "UpdatedAt"))
            {
                entry.Property("UpdatedAt").CurrentValue = DateTime.UtcNow;
            }

            if (entry.State == EntityState.Modified &&
                entry.Properties.Any(p => p.Metadata.Name == "Version"))
            {
                entry.Property("Version").CurrentValue = (int)entry.Property("Version").CurrentValue + 1;
            }
        }

        return await base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Map all DateOnly properties to MySQL 'date' columns via value converter
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateOnly))
                {
                    property.SetValueConverter(
                        new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateOnly, DateTime>(
                            d => d.ToDateTime(TimeOnly.MinValue),
                            dt => DateOnly.FromDateTime(dt)));
                    property.SetColumnType("date");
                }
                else if (property.ClrType == typeof(DateOnly?))
                {
                    property.SetValueConverter(
                        new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateOnly?, DateTime?>(
                            d => d.HasValue ? d.Value.ToDateTime(TimeOnly.MinValue) : null,
                            dt => dt.HasValue ? DateOnly.FromDateTime(dt.Value) : null));
                    property.SetColumnType("date");
                }
            }
        }

        // Set UpdatedAt DateTime? columns to datetime(6) for microsecond precision
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.Name == "UpdatedAt" && property.ClrType == typeof(DateTime?))
                {
                    property.SetColumnType("datetime(6)");
                }
            }
        }

        // Configure enums to be stored as strings in MySQL
        // EF Core will automatically convert enum values to/from strings

        modelBuilder.Entity<ClientType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("client_types_pkey");

            entity.ToTable("client_types");

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<Client>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("clients_pkey");

            entity.ToTable("clients");

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.ClientTypeId).HasColumnName("client_type_id");
            entity.Property(e => e.Phone).HasColumnName("phone");
            entity.Property(e => e.Address).HasColumnName("address");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.CreditLimit)
                .HasPrecision(14, 2)
                .HasColumnName("credit_limit");
            entity.Property(e => e.OpeningBalance)
                .HasPrecision(14, 2)
                .HasDefaultValueSql("0")
                .HasColumnName("opening_balance");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");

            entity.HasOne(d => d.ClientType).WithMany(p => p.Clients)
                .HasForeignKey(d => d.ClientTypeId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("clients_client_type_id_fkey");
            entity.HasOne(d => d.User).WithMany(p => p.Clients)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("clients_user_id_fkey");
        });

        modelBuilder.Entity<Expense>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("expenses_pkey");

            entity.ToTable("expenses");

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.ExpenseTypeId).HasColumnName("expense_type_id");
            entity.Property(e => e.Amount)
                .HasPrecision(14, 2)
                .HasColumnName("amount");
            entity.Property(e => e.TransModeId).HasColumnName("trans_mode_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.TransCategoryId).HasColumnName("trans_category_id");
            entity.Property(e => e.TransactionId).HasColumnName("transaction_id");
            entity.Property(e => e.ExpenseDate)
                .HasColumnType("date")
                .HasColumnName("expense_date");
            entity.Property(e => e.ExpenseDateHijri)
                .HasMaxLength(10)
                .HasColumnName("expense_date_hijri");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");

            entity.HasOne(d => d.ExpenseType).WithMany(p => p.Expenses)
                .HasForeignKey(d => d.ExpenseTypeId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("expenses_expense_type_id_fkey");
            entity.HasOne(d => d.TransMode).WithMany(p => p.Expenses)
                .HasForeignKey(d => d.TransModeId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("expenses_trans_mode_id_fkey");
            entity.HasOne(d => d.User).WithMany(p => p.Expenses)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("expenses_user_id_fkey");
            entity.HasOne(d => d.TransCategory).WithMany(p => p.Expenses)
                .HasForeignKey(d => d.TransCategoryId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("expenses_trans_category_id_fkey");
            entity.HasOne(d => d.Transaction).WithMany(p => p.Expenses)
                .HasForeignKey(d => d.TransactionId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("expenses_transaction_id_fkey");
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("orders_pkey");

            entity.ToTable("orders");

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.StatusId).HasColumnName("status_id");
            entity.Property(e => e.PaymentTypeId).HasColumnName("payment_type_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.OrderDate)
                .HasColumnType("date")
                .HasColumnName("order_date");
            entity.Property(e => e.OrderDateHijri)
                .HasMaxLength(10)
                .HasColumnName("order_date_hijri");
            entity.Property(e => e.Version)
                .IsConcurrencyToken()
                .HasDefaultValue(0)
                .HasColumnName("version");

            entity.HasOne(d => d.Client).WithMany(p => p.Orders)
                .HasForeignKey(d => d.ClientId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("orders_client_id_fkey");
            entity.HasOne(d => d.Status).WithMany(p => p.Orders)
                .HasForeignKey(d => d.StatusId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("orders_status_id_fkey");
            entity.HasOne(d => d.PaymentType).WithMany(p => p.Orders)
                .HasForeignKey(d => d.PaymentTypeId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("orders_payment_type_id_fkey");
        });

        modelBuilder.Entity<OrderLine>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("order_lines_pkey");

            entity.ToTable("order_lines");

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.OrderId).HasColumnName("order_id");
            entity.Property(e => e.ProductId).HasColumnName("product_id");
            entity.Property(e => e.Qty)
                .HasPrecision(14, 2)
                .HasColumnName("qty");
            entity.Property(e => e.UnitPrice)
                .HasPrecision(14, 4)
                .HasColumnName("unit_price");

            entity.HasOne(d => d.Order).WithMany(p => p.OrderLines)
                .HasForeignKey(d => d.OrderId)
                .HasConstraintName("order_lines_order_id_fkey");

            entity.HasOne(d => d.Product).WithMany(p => p.OrderLines)
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("order_lines_product_id_fkey");
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("payments_pkey");

            entity.ToTable("payments");

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.PartyClientId).HasColumnName("party_client_id");
            entity.Property(e => e.PaymentDirectionId).HasColumnName("payment_direction_id");
            entity.Property(e => e.TransModeId).HasColumnName("trans_mode_id");
            entity.Property(e => e.Amount)
                .HasPrecision(14, 2)
                .HasColumnName("amount");
            entity.Property(e => e.PaymentDate)
                .HasColumnType("date")
                .HasColumnName("payment_date");
            entity.Property(e => e.PaymentDateHijri)
                .HasMaxLength(10)
                .HasColumnName("payment_date_hijri");

            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.IsReversed)
                .HasDefaultValue(false)
                .HasColumnName("is_reversed");
            entity.Property(e => e.ReversedByPaymentId).HasColumnName("reversed_by_payment_id");
            entity.Property(e => e.OriginalPaymentId).HasColumnName("original_payment_id");
            entity.Property(e => e.TransactionId).HasColumnName("transaction_id");
            entity.Property(e => e.Version)
                .IsConcurrencyToken()
                .HasDefaultValue(0)
                .HasColumnName("version");

            entity.HasOne(d => d.PartyClient).WithMany(p => p.Payments)
                .HasForeignKey(d => d.PartyClientId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("payments_party_client_id_fkey");

            entity.HasOne(d => d.PaymentDirection).WithMany(p => p.Payments)
                .HasForeignKey(d => d.PaymentDirectionId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("payments_payment_direction_id_fkey");

            entity.HasOne(d => d.TransMode).WithMany(p => p.Payments)
                .HasForeignKey(d => d.TransModeId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("payments_trans_mode_id_fkey");

            entity.HasOne(d => d.User).WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("payments_user_id_fkey");

            entity.HasOne(d => d.Transaction).WithMany()
                .HasForeignKey(d => d.TransactionId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("payments_transaction_id_fkey");

            // Self-referencing for reversal chain
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(d => d.ReversedByPaymentId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("payments_reversed_by_payment_id_fkey");

            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(d => d.OriginalPaymentId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("payments_original_payment_id_fkey");
        });

        modelBuilder.Entity<PaymentAllocation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("payment_allocations_pkey");

            entity.ToTable("payment_allocations");

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.PaymentId).HasColumnName("payment_id");
            entity.Property(e => e.OrderId).HasColumnName("order_id");
            entity.Property(e => e.PurchaseId).HasColumnName("purchase_id");
            entity.Property(e => e.AllocatedAmount)
                .HasPrecision(14, 2)
                .HasColumnName("allocated_amount");

            entity.HasOne(d => d.Payment).WithMany(p => p.Allocations)
                .HasForeignKey(d => d.PaymentId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("payment_allocations_payment_id_fkey");

            entity.HasOne(d => d.Order).WithMany(p => p.PaymentAllocations)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("payment_allocations_order_id_fkey");

            entity.HasOne(d => d.Purchase).WithMany(p => p.PaymentAllocations)
                .HasForeignKey(d => d.PurchaseId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("payment_allocations_purchase_id_fkey");

            entity.Property(e => e.InvoiceId).HasColumnName("invoice_id");
            entity.HasOne(e => e.Invoice).WithMany(i => i.PaymentAllocations).HasForeignKey(e => e.InvoiceId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("products_pkey");

            entity.ToTable("products");

            entity.HasIndex(e => e.Sku, "products_sku_key").IsUnique();

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
            entity.Property(e => e.DefaultCost)
                .HasPrecision(14, 2)
                .HasDefaultValueSql("0")
                .HasColumnName("default_cost");
            entity.Property(e => e.DefaultPrice)
                .HasPrecision(14, 2)
                .HasDefaultValueSql("0")
                .HasColumnName("default_price");
            entity.Property(e => e.Quantity)
                .HasPrecision(14, 2)
                .HasDefaultValueSql("0")
                .HasColumnName("quantity");
            entity.Property(e => e.AverageCost)
                .HasPrecision(14, 4)
                .HasColumnName("average_cost");
            entity.Property(e => e.AveragePrice)
                .HasPrecision(14, 4)
                .HasColumnName("average_price");
            entity.Property(e => e.CostChangeCount)
                .HasDefaultValue(0)
                .HasColumnName("cost_change_count");
            entity.Property(e => e.PriceChangeCount)
                .HasDefaultValue(0)
                .HasColumnName("price_change_count");
            entity.Property(e => e.TotalQuantityPurchased)
                .HasPrecision(14, 2)
                .HasDefaultValueSql("0")
                .HasColumnName("total_quantity_purchased");
            entity.Property(e => e.TotalQuantitySold)
                .HasPrecision(14, 2)
                .HasDefaultValueSql("0")
                .HasColumnName("total_quantity_sold");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.ReorderLevel)
                .HasDefaultValue(0)
                .HasColumnName("reorder_level");
            entity.Property(e => e.Sku).HasColumnName("sku");
            entity.Property(e => e.UnitId).HasColumnName("unit_id");
            entity.Property(e => e.Version)
                .IsConcurrencyToken()
                .HasDefaultValue(0)
                .HasColumnName("version");

            entity.HasOne(d => d.Unit).WithMany()
                .HasForeignKey(d => d.UnitId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Purchase>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("purchases_pkey");

            entity.ToTable("purchases");

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.SupplierId).HasColumnName("supplier_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.PaymentTypeId).HasColumnName("payment_type_id");
            entity.Property(e => e.PurchaseDate)
                .HasColumnType("date")
                .HasColumnName("purchase_date");
            entity.Property(e => e.PurchaseDateHijri)
                .HasMaxLength(10)
                .HasColumnName("purchase_date_hijri");
            entity.Property(e => e.Version)
                .IsConcurrencyToken()
                .HasDefaultValue(0)
                .HasColumnName("version");

            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");

            entity.Property(e => e.StatusId).HasColumnName("status_id");

            entity.HasOne(d => d.Supplier).WithMany(p => p.Purchases)
                .HasForeignKey(d => d.SupplierId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("purchases_supplier_id_fkey");
            entity.HasOne(d => d.Status).WithMany(p => p.Purchases)
                .HasForeignKey(d => d.StatusId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("purchases_status_id_fkey");
            entity.HasOne(d => d.PaymentType).WithMany(p => p.Purchases)
                .HasForeignKey(d => d.PaymentTypeId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("purchases_payment_type_id_fkey");
        });

        modelBuilder.Entity<PurchaseLine>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("purchase_lines_pkey");

            entity.ToTable("purchase_lines");

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.ProductId).HasColumnName("product_id");
            entity.Property(e => e.PurchaseId).HasColumnName("purchase_id");
            entity.Property(e => e.Qty)
                .HasPrecision(14, 2)
                .HasColumnName("qty");
            entity.Property(e => e.UnitCost)
                .HasPrecision(14, 4)
                .HasColumnName("unit_cost");

            entity.HasOne(d => d.Product).WithMany(p => p.PurchaseLines)
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("purchase_lines_product_id_fkey");

            entity.HasOne(d => d.Purchase).WithMany(p => p.PurchaseLines)
                .HasForeignKey(d => d.PurchaseId)
                .HasConstraintName("purchase_lines_purchase_id_fkey");
        });

        modelBuilder.Entity<StockMovement>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("stock_movements_pkey");

            entity.ToTable("stock_movements");

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.ProductId).HasColumnName("product_id");
            entity.Property(e => e.MovementTypeId).HasColumnName("movement_type_id");
            entity.Property(e => e.MovementSourceId).HasColumnName("movement_source_id");
            entity.Property(e => e.Qty)
                .HasPrecision(14, 2)
                .HasColumnName("qty")
                .HasDefaultValueSql("0");
            entity.Property(e => e.UnitCost)
                .HasPrecision(14, 4)
                .HasColumnName("unit_cost");
            entity.Property(e => e.UnitPrice)
                .HasPrecision(14, 4)
                .HasColumnName("unit_price");
            entity.Property(e => e.AverageCostAtMovement)
                .HasPrecision(14, 4)
                .HasColumnName("average_cost_at_movement");
            entity.Property(e => e.AveragePriceAtMovement)
                .HasPrecision(14, 4)
                .HasColumnName("average_price_at_movement");
            entity.Property(e => e.MovementDate)
                .HasColumnType("date")
                .HasColumnName("movement_date");
            entity.Property(e => e.MovementDateHijri)
                .HasMaxLength(10)
                .HasColumnName("movement_date_hijri");

            entity.HasOne(d => d.Product).WithMany(p => p.StockMovements)
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("stock_movements_product_id_fkey");
            
            entity.HasOne(d => d.MovementType).WithMany(p => p.StockMovements)
                .HasForeignKey(d => d.MovementTypeId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("stock_movements_movement_type_id_fkey");
            
            entity.HasOne(d => d.MovementSource).WithMany(p => p.StockMovements)
                .HasForeignKey(d => d.MovementSourceId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("stock_movements_movement_source_id_fkey");
        });

        modelBuilder.Entity<Transaction>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("transactions_pkey");

            entity.ToTable("transactions");

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.ProductId).HasColumnName("product_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.TransTypeId).HasColumnName("trans_type_id");
            entity.Property(e => e.TransModeId).HasColumnName("trans_mode_id");
            entity.Property(e => e.TransCategoryId).HasColumnName("trans_category_id");
            entity.Property(e => e.Amount)
                .HasPrecision(14, 2)
                .HasColumnName("amount");
            entity.Property(e => e.TransDate)
                .HasColumnType("date")
                .HasColumnName("trans_date");
            entity.Property(e => e.TransDateHijri)
                .HasMaxLength(10)
                .HasColumnName("trans_date_hijri");
                
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");

            entity.HasOne(d => d.Client).WithMany(p => p.Transactions)
                .HasForeignKey(d => d.ClientId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("transactions_client_id_fkey");

            entity.HasOne(d => d.Product).WithMany(p => p.Transactions)
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("transactions_product_id_fkey");

            entity.HasOne(d => d.User).WithMany(p => p.Transactions)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("transactions_user_id_fkey");

            entity.HasOne(d => d.TransType).WithMany(p => p.Transactions)
                .HasForeignKey(d => d.TransTypeId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("transactions_trans_type_id_fkey");

            entity.HasOne(d => d.TransMode).WithMany(p => p.Transactions)
                .HasForeignKey(d => d.TransModeId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("transactions_trans_mode_id_fkey");

            entity.HasOne(d => d.TransCategory).WithMany(p => p.Transactions)
                .HasForeignKey(d => d.TransCategoryId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("transactions_trans_category_id_fkey");

            entity.Property(e => e.OrderId).HasColumnName("OrderId");
            entity.HasOne(d => d.Order).WithMany(p => p.Transactions)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK_transactions_orders_OrderId");

            entity.Property(e => e.PurchaseId).HasColumnName("PurchaseId");
            entity.HasOne(d => d.Purchase).WithMany(p => p.Transactions)
                .HasForeignKey(d => d.PurchaseId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK_transactions_purchases_PurchaseId");

            entity.Property(e => e.InvoiceId).HasColumnName("invoice_id");
            entity.HasOne(e => e.Invoice).WithMany(i => i.Transactions).HasForeignKey(e => e.InvoiceId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("users");

            entity.HasIndex(e => e.Name, "users_name_key");
            entity.HasIndex(e => e.Email, "IX_users_email");
            entity.HasIndex(e => e.IsActive, "IX_users_is_active");
            entity.HasIndex(e => new { e.IsActive, e.CreatedAt }, "IX_users_is_active_created_at");

            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.RoleId).HasColumnName("role_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");

            // Map Identity properties to existing column names
            entity.Property(e => e.UserName).HasColumnName("user_name");
            entity.Property(e => e.Email).HasColumnName("email");
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.PasswordHash).HasColumnName("password_hash");
            entity.Property(e => e.SecurityStamp).HasColumnName("security_stamp");
            entity.Property(e => e.ConcurrencyStamp).HasColumnName("concurrency_stamp");
            entity.Property(e => e.PhoneNumber).HasColumnName("phone_number");
            entity.Property(e => e.PhoneNumberConfirmed).HasColumnName("phone_number_confirmed");
            entity.Property(e => e.TwoFactorEnabled).HasColumnName("two_factor_enabled");
            entity.Property(e => e.LockoutEnd).HasColumnName("lockout_end");
            entity.Property(e => e.LockoutEnabled).HasColumnName("lockout_enabled");
            entity.Property(e => e.AccessFailedCount).HasColumnName("access_failed_count");
            entity.Property(e => e.EmailConfirmed).HasDefaultValue(false).HasColumnName("email_confirmed");
            entity.Property(e => e.NormalizedEmail).HasColumnName("normalized_email");
            entity.Property(e => e.NormalizedUserName).HasColumnName("normalized_user_name");

            entity.HasOne(d => d.Role).WithMany(r => r.Users)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("users_role_id_fkey");
        });

        // Configure Identity Role to use custom table name (optional - if you want to use Identity roles)
        modelBuilder.Entity<IdentityRole<int>>(entity =>
        {
            entity.ToTable("aspnet_roles");
        });

        // Configure Identity UserRole (many-to-many) to use custom table name
        modelBuilder.Entity<IdentityUserRole<int>>(entity =>
        {
            entity.ToTable("aspnet_user_roles");
        });

        // Configure Identity UserClaim
        modelBuilder.Entity<IdentityUserClaim<int>>(entity =>
        {
            entity.ToTable("aspnet_user_claims");
        });

        // Configure Identity UserLogin
        modelBuilder.Entity<IdentityUserLogin<int>>(entity =>
        {
            entity.ToTable("aspnet_user_logins");
        });

        // Configure Identity UserToken
        modelBuilder.Entity<IdentityUserToken<int>>(entity =>
        {
            entity.ToTable("aspnet_user_tokens");
        });

        // Configure Identity RoleClaim
        modelBuilder.Entity<IdentityRoleClaim<int>>(entity =>
        {
            entity.ToTable("aspnet_role_claims");
        });
        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("user_roles_pkey");
            entity.ToTable("user_roles");
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<OrderStatus>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("order_statuses_pkey");
            entity.ToTable("order_statuses");
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<PurchaseStatus>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("purchase_statuses_pkey");
            entity.ToTable("purchase_statuses");
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<PaymentType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("payment_types_pkey");
            entity.ToTable("payment_types");
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<TransCategory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("trans_categories_pkey");
            entity.ToTable("trans_categories");
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<TransMode>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("trans_modes_pkey");
            entity.ToTable("trans_modes");
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<TransType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("trans_types_pkey");
            entity.ToTable("trans_types");
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<PaymentDirection>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("payment_directions_pkey");
            entity.ToTable("payment_directions");
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<MovementType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("movement_types_pkey");
            entity.ToTable("movement_types");
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<MovementSource>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("movement_sources_pkey");
            entity.ToTable("movement_sources");
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<ExpenseType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("expense_types_pkey");
            entity.ToTable("expense_types");
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<VClientBalance>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_client_balance");

            entity.Property(e => e.Balance)
                .HasPrecision(14, 2)
                .HasColumnName("balance");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.Name).HasColumnName("name");
        });

        modelBuilder.Entity<VMonthlyProfitLoss>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_monthly_profit_loss");

            entity.Property(e => e.GrossProfit)
                .HasPrecision(14, 2)
                .HasColumnName("gross_profit");
            entity.Property(e => e.Month).HasColumnName("month");
            entity.Property(e => e.NetProfit)
                .HasPrecision(14, 2)
                .HasColumnName("net_profit");
            entity.Property(e => e.TotalExpenses)
                .HasPrecision(14, 2)
                .HasColumnName("total_expenses");
            entity.Property(e => e.TotalPurchases)
                .HasPrecision(14, 2)
                .HasColumnName("total_purchases");
            entity.Property(e => e.TotalSales)
                .HasPrecision(14, 2)
                .HasColumnName("total_sales");
        });

        modelBuilder.Entity<VMonthlyCreditDebit>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_monthly_credit_debit");
            entity.Property(e => e.Balance)
                .HasPrecision(14, 2)
                .HasColumnName("balance");
            entity.Property(e => e.Month).HasColumnName("month");
            entity.Property(e => e.TotalCredit)
                .HasPrecision(14, 2)
                .HasColumnName("total_credit");
            entity.Property(e => e.TotalDebit)
                .HasPrecision(14, 2)
                .HasColumnName("total_debit");
            entity.Property(e => e.Id).HasColumnName("id");
        });

        modelBuilder.Entity<VMonthlyProfitLossHijri>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_monthly_profit_loss_hijri");

            entity.Property(e => e.GrossProfit)
                .HasPrecision(14, 2)
                .HasColumnName("gross_profit");
            entity.Property(e => e.HijriMonth).HasColumnName("hijri_month");
            entity.Property(e => e.NetProfit)
                .HasPrecision(14, 2)
                .HasColumnName("net_profit");
            entity.Property(e => e.TotalExpenses)
                .HasPrecision(14, 2)
                .HasColumnName("total_expenses");
            entity.Property(e => e.TotalPurchases)
                .HasPrecision(14, 2)
                .HasColumnName("total_purchases");
            entity.Property(e => e.TotalSales)
                .HasPrecision(14, 2)
                .HasColumnName("total_sales");
        });

        modelBuilder.Entity<VMonthlyCreditDebitHijri>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_monthly_credit_debit_hijri");
            entity.Property(e => e.Balance)
                .HasPrecision(14, 2)
                .HasColumnName("balance");
            entity.Property(e => e.HijriMonth).HasColumnName("hijri_month");
            entity.Property(e => e.TotalCredit)
                .HasPrecision(14, 2)
                .HasColumnName("total_credit");
            entity.Property(e => e.TotalDebit)
                .HasPrecision(14, 2)
                .HasColumnName("total_debit");
            entity.Property(e => e.Id).HasColumnName("id");
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("refresh_tokens_pkey");
            entity.ToTable("refresh_tokens");
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("id");
            entity.Property(e => e.Token)
                .IsRequired()
                .HasMaxLength(255)
                .HasColumnName("token");
            entity.Property(e => e.UserId)
                .IsRequired()
                .HasColumnName("user_id");
            entity.Property(e => e.ExpiresAt)
                .IsRequired()
                .HasColumnType("datetime")
                .HasColumnName("expires_at");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("NOW()")
                .HasColumnType("datetime");
            entity.Property(e => e.CreatedByIp)
                .HasColumnName("created_by_ip");
            entity.Property(e => e.RevokedAt)
                .HasColumnName("revoked_at");
            entity.Property(e => e.RevokedByIp)
                .HasColumnName("revoked_by_ip");
            entity.Property(e => e.ReplacedByToken)
                .HasMaxLength(255)
                .HasColumnName("replaced_by_token");

            entity.HasIndex(e => e.Token).HasDatabaseName("idx_refresh_tokens_token");
            entity.HasIndex(e => e.UserId).HasDatabaseName("idx_refresh_tokens_user_id");

            entity.HasOne(d => d.User)
                .WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("refresh_tokens_user_id_fkey");

        });
        modelBuilder.Entity<ProductUser>(entity =>
        {
            entity.HasKey(e => new { e.ProductId, e.UserId}).HasName("product_users_pkey"); 
            entity.ToTable("product_users");
            entity.Property(e => e.ProductId).HasColumnName("product_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Date)
                .HasColumnType("date")
                .HasColumnName("date");

            entity.HasOne(d => d.Product)
                .WithMany(p => p.ProductUsers)
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("product_users_product_id_fkey");
            entity.HasOne(d => d.User)
                .WithMany(p => p.ProductUsers)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("product_users_user_id_fkey");
        });

        modelBuilder.Entity<InvoiceStatus>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("invoice_statuses_pkey");
            entity.ToTable("invoice_statuses");
            entity.Property(e => e.Id).ValueGeneratedOnAdd().HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
        });

        modelBuilder.Entity<Unit>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("units_pkey");
            entity.ToTable("units");
            entity.Property(e => e.Id).ValueGeneratedOnAdd().HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
        });

        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("invoices_pkey");
            entity.ToTable("invoices");
            entity.Property(e => e.Id).ValueGeneratedOnAdd().HasColumnName("id");
            entity.Property(e => e.InvoiceNumber).HasColumnName("invoice_number");
            entity.Property(e => e.OrderId).HasColumnName("order_id");
            entity.Property(e => e.PurchaseId).HasColumnName("purchase_id");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.InvoiceStatusId).HasColumnName("invoice_status_id");
            entity.Property(e => e.IssueDate).HasColumnName("issue_date");
            entity.Property(e => e.DueDate).HasColumnName("due_date");
            entity.Property(e => e.IssueDateHijri).HasMaxLength(10).HasColumnName("issue_date_hijri");
            entity.Property(e => e.DueDateHijri).HasMaxLength(10).HasColumnName("due_date_hijri");
            entity.Property(e => e.TotalAmount).HasColumnName("total_amount").HasColumnType("decimal(14,2)");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");

            entity.HasOne(e => e.InvoiceStatus).WithMany(s => s.Invoices).HasForeignKey(e => e.InvoiceStatusId);
            entity.HasOne(e => e.Order).WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(e => e.Purchase).WithMany().HasForeignKey(e => e.PurchaseId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(e => e.CreatedByUser).WithMany().HasForeignKey(e => e.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<InvoiceLine>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("invoice_lines_pkey");
            entity.ToTable("invoice_lines");
            entity.Property(e => e.Id).ValueGeneratedOnAdd().HasColumnName("id");
            entity.Property(e => e.InvoiceId).HasColumnName("invoice_id");
            entity.Property(e => e.ProductName).HasColumnName("product_name");
            entity.Property(e => e.Qty).HasColumnName("qty").HasColumnType("decimal(14,2)");
            entity.Property(e => e.UnitPrice).HasColumnName("unit_price").HasColumnType("decimal(14,4)");
            entity.Property(e => e.LineTotal).HasColumnName("line_total").HasColumnType("decimal(14,2)");
            entity.HasOne(e => e.Invoice).WithMany(i => i.InvoiceLines).HasForeignKey(e => e.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("notifications_pkey");
            entity.ToTable("notifications");
            entity.Property(e => e.Id).ValueGeneratedOnAdd().HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Type).HasColumnName("type");
            entity.Property(e => e.Title).HasColumnName("title");
            entity.Property(e => e.Body).HasColumnName("body");
            entity.Property(e => e.EntityId).HasColumnName("entity_id");
            entity.Property(e => e.IsRead).HasColumnName("is_read");
            entity.Property(e => e.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("datetime(6)")
                .HasConversion(
                    v => v,
                    v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
