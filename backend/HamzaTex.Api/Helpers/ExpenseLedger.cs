namespace HamzaTex.Api.Helpers;

/// <summary>
/// Shared ledger mapping for expense types ↔ transaction categories.
/// Seeded ExpenseType ids 1–8 map 1:1 by name onto TransCategory ids 3,4,10–15.
/// P&amp;L / dashboard / reports must treat all of these category ids as expenses — not only 3 and 4.
/// </summary>
public static class ExpenseLedger
{
    /// <summary>ExpenseTypeId → TransCategoryId for all seeded expense types.</summary>
    public static readonly IReadOnlyDictionary<int, int> TypeToCategory = new Dictionary<int, int>
    {
        { 1, 3 },  // Office Expenses
        { 2, 4 },  // Home Expenses
        { 3, 10 }, // General Expenses
        { 4, 11 }, // Entertainment Expenses
        { 5, 12 }, // Cartidge Expenses
        { 6, 13 }, // Folding Expenses
        { 7, 14 }, // Bill Expenses
        { 8, 15 }, // Other Expenses
    };

    /// <summary>All seeded expense-type ids (cannot be deleted).</summary>
    public static readonly IReadOnlySet<int> SeededTypeIds = new HashSet<int>(TypeToCategory.Keys);

    /// <summary>TransCategory ids that count toward total expenses in P&amp;L / dashboard / reports.</summary>
    public static readonly int[] CategoryIds = [3, 4, 10, 11, 12, 13, 14, 15];

    /// <summary>Fallback ledger category when a custom expense type has no mapping (General Expenses).</summary>
    public const int DefaultCategoryId = 10;

    public static bool IsExpenseCategory(int? transCategoryId) =>
        transCategoryId is int id && CategoryIds.Contains(id);

    public static bool TryGetCategoryForType(int expenseTypeId, out int transCategoryId) =>
        TypeToCategory.TryGetValue(expenseTypeId, out transCategoryId);
}
