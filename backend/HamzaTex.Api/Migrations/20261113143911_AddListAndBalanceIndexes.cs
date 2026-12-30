using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamzaTex.Api.Migrations
{
    /// <summary>
    /// Staff list paging indexes (user_id, date), covering indexes for v_client_balance, and removal of
    /// single-column indexes whose column already leads a composite index.
    /// </summary>
    public partial class AddListAndBalanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Create before drop: MySQL refuses to drop an index a foreign key relies on (error 1553)
            // until another index leading with the same column exists.
            migrationBuilder.CreateIndex(
                name: "IX_orders_user_date",
                table: "orders",
                columns: new[] { "user_id", "order_date" });

            migrationBuilder.CreateIndex(
                name: "IX_purchases_user_date",
                table: "purchases",
                columns: new[] { "user_id", "purchase_date" });

            migrationBuilder.CreateIndex(
                name: "IX_transactions_category_client_amount",
                table: "transactions",
                columns: new[] { "trans_category_id", "client_id", "amount" });

            migrationBuilder.CreateIndex(
                name: "IX_payments_balance",
                table: "payments",
                columns: new[] { "payment_direction_id", "is_reversed", "original_payment_id", "party_client_id", "amount" });

            migrationBuilder.DropIndex(
                name: "IX_orders_client_id",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "IX_orders_status_id",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "IX_purchases_supplier_id",
                table: "purchases");

            migrationBuilder.DropIndex(
                name: "IX_transactions_client_id",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "IX_transactions_user_id",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "IX_transactions_trans_type_id",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "IX_transactions_trans_category_id",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "IX_payments_party_client_id",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "IX_payments_payment_direction_id",
                table: "payments");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Create before drop: MySQL refuses to drop an index a foreign key relies on (error 1553)
            // until another index leading with the same column exists.
            migrationBuilder.CreateIndex(
                name: "IX_orders_client_id",
                table: "orders",
                column: "client_id");

            migrationBuilder.CreateIndex(
                name: "IX_orders_status_id",
                table: "orders",
                column: "status_id");

            migrationBuilder.CreateIndex(
                name: "IX_purchases_supplier_id",
                table: "purchases",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "IX_transactions_client_id",
                table: "transactions",
                column: "client_id");

            migrationBuilder.CreateIndex(
                name: "IX_transactions_user_id",
                table: "transactions",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_transactions_trans_type_id",
                table: "transactions",
                column: "trans_type_id");

            migrationBuilder.CreateIndex(
                name: "IX_transactions_trans_category_id",
                table: "transactions",
                column: "trans_category_id");

            migrationBuilder.CreateIndex(
                name: "IX_payments_party_client_id",
                table: "payments",
                column: "party_client_id");

            migrationBuilder.CreateIndex(
                name: "IX_payments_payment_direction_id",
                table: "payments",
                column: "payment_direction_id");

            migrationBuilder.DropIndex(
                name: "IX_orders_user_date",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "IX_purchases_user_date",
                table: "purchases");

            migrationBuilder.DropIndex(
                name: "IX_transactions_category_client_amount",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "IX_payments_balance",
                table: "payments");
        }
    }
}
