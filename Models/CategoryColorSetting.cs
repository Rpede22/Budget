using CommunityToolkit.Mvvm.ComponentModel;

namespace BudgetProgram.Models;

public partial class CategoryColorSetting : ObservableObject
{
    [ObservableProperty]
    private string category = string.Empty;

    [ObservableProperty]
    private string colorHex = "#7FA9FF";
}
