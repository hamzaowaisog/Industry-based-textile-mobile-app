namespace HamzaTex.Api.Services.ViewModel;

public class ExpenseCreateViewModel
{
    public int ExpenseTypeId { get; set; }
    public decimal Amount { get; set; }
    public int TransModeId { get; set; }
    /// <summary>Optional. Auto-derived from ExpenseTypeId for seeded types (1→3 … 8→15). Custom types match TransCategory by name or default to General Expenses (10).</summary>
    public int? TransCategoryId { get; set; }
    /// <summary>Omit or set null to use today's UTC date.</summary>
    public DateOnly? ExpenseDate { get; set; }
    /// <summary>Optional Hijri override, "yyyy-MM-dd" in Hijri terms. Omit to auto-compute from ExpenseDate.</summary>
    public string? ExpenseDateHijri { get; set; }
    public string? Notes { get; set; }
}

public class ExpenseUpdateViewModel
{
    public decimal Amount { get; set; }
    public int TransModeId { get; set; }
    /// <summary>Omit or set null to leave the existing date unchanged.</summary>
    public DateOnly? ExpenseDate { get; set; }
    public string? Notes { get; set; }
}

public class ExpenseTypeCreateViewModel
{
    public string Name { get; set; } = string.Empty;
}

public class ExpenseTypeUpdateViewModel
{
    public string Name { get; set; } = string.Empty;
}
