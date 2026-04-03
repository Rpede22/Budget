using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BudgetProgram.Models;

public partial class YearMonthSummary : ObservableObject
{
    [ObservableProperty]
    private string monthLabel = string.Empty;

    [ObservableProperty]
    private decimal total;

    [ObservableProperty]
    private decimal budget;

    [ObservableProperty]
    private decimal allocated;

    [ObservableProperty]
    private double barHeight;

    public ObservableCollection<YearMonthCategorySlice> Segments { get; } = [];
}