using CommunityToolkit.Mvvm.ComponentModel;

namespace BudgetProgram.Models;

public partial class MonthSelectionItem : ObservableObject
{
    [ObservableProperty]
    private int monthIndex;

    [ObservableProperty]
    private string monthName = string.Empty;

    [ObservableProperty]
    private bool isSelected;
}
