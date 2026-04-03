namespace BudgetProgram.Models;

public class PieSliceViewModel
{
    public string Category { get; set; } = "";
    public decimal Amount { get; set; }
    public double Percentage { get; set; }
    public string PathData { get; set; } = string.Empty;
    public string FillColor { get; set; } = "#7FA9FF";
    public string Label => $"{Category}: {Amount:N2} kr.";
}