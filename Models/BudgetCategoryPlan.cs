using System;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BudgetProgram.Models;

public partial class BudgetCategoryPlan : ObservableObject
{
    [ObservableProperty]
    private string category = string.Empty;

    [ObservableProperty]
    private decimal amount;

    [ObservableProperty]
    private string frequency = "Månedligt";

    [ObservableProperty]
    private int allocationMonthIndex;

    [ObservableProperty]
    private int allocationYear;

    public string FrequencyDisplay => Frequency == "Valgte måneder"
        ? $"{Frequency} ({new DateTime(2000, AllocationMonthIndex + 1, 1).ToString("MMM", new CultureInfo("da-DK"))})"
        : AllocationYear == 0
            ? "Månedligt (standard)"
        : Frequency;

    partial void OnFrequencyChanged(string value)
    {
        OnPropertyChanged(nameof(FrequencyDisplay));
    }

    partial void OnAllocationMonthIndexChanged(int value)
    {
        OnPropertyChanged(nameof(FrequencyDisplay));
    }

    partial void OnAllocationYearChanged(int value)
    {
        OnPropertyChanged(nameof(FrequencyDisplay));
    }
}