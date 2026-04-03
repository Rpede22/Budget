using System;

namespace BudgetProgram.Models;

public class Expense
{
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Frequency { get; set; } = "Månedligt";
    public int AllocationYear { get; set; } = DateTime.Now.Year;
    public int AllocationMonthIndex { get; set; } = DateTime.Now.Month - 1;
    public string DateLabel { get; set; } = string.Empty;
}
