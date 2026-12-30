using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamzaTex.Api.Migrations;

/// <summary>
/// Expand P&amp;L expense buckets beyond Office/Home (3,4) to all seeded expense
/// ledger categories (10–15).
/// Intentionally a no-op migration: <c>SeedData.EnsureProfitLossViewsAsync</c> recreates
/// both views with this exact definition on every startup, wrapped in a try/catch that
/// logs instead of throwing. Doing the CREATE OR REPLACE here too would run it a second
/// time with no fault tolerance — a raw-SQL failure inside Migrate() is fail-closed by
/// design (Program.cs) and would crash the API on deploy. This migration exists only so
/// the change is recorded in migration history; the seed step is the single source of
/// truth for the view definitions.
/// </summary>
public partial class ExpandExpenseCategoriesInProfitLossViews : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // No-op — see class summary. SeedData.EnsureProfitLossViewsAsync owns this view.
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // No-op — see class summary.
    }
}
