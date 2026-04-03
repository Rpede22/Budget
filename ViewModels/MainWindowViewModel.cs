using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using BudgetProgram.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BudgetProgram.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private static readonly string[] DistinctColors =
    [
        "#4E79A7", "#F28E2B", "#E15759", "#76B7B2", "#59A14F",
        "#EDC948", "#B07AA1", "#FF9DA7", "#9C755F", "#BAB0AC",
        "#1F77B4", "#FF7F0E", "#2CA02C", "#D62728", "#9467BD",
        "#8C564B", "#E377C2", "#7F7F7F", "#BCBD22", "#17BECF"
    ];

    private static readonly Dictionary<string, string> DefaultCategoryColors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Bolig"] = DistinctColors[0],
        ["Mad"] = DistinctColors[1],
        ["Transport"] = DistinctColors[2],
        ["Øvrige Faste"] = DistinctColors[3],
        ["Diverse"] = DistinctColors[4],
        ["Opsparing"] = DistinctColors[5]
    };

    private static readonly Regex HexColorRegex = new("^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$", RegexOptions.Compiled);

    private static readonly string[] StandardCategories =
    [
        "Bolig",
        "Mad",
        "Transport",
        "Øvrige Faste",
        "Diverse",
        "Opsparing"
    ];

    private static readonly string[] FrequencyOptionsInternal =
    [
        "Månedligt",
        "Valgte måneder"
    ];

    private static readonly string[] MonthOptionsInternal =
    [
        "januar", "februar", "marts", "april", "maj", "juni",
        "juli", "august", "september", "oktober", "november", "december"
    ];

    public ObservableCollection<string> Categories { get; } = new(StandardCategories);
    public ObservableCollection<string> FrequencyOptions { get; } = new(FrequencyOptionsInternal);
    public ObservableCollection<string> MonthOptions { get; } = new(MonthOptionsInternal);
    public ObservableCollection<MonthSelectionItem> MonthSelections { get; } = [];
    public ObservableCollection<BudgetCategoryPlan> Plans { get; } = [];
    public ObservableCollection<Expense> Expenses { get; } = [];
    public ObservableCollection<YearMonthSummary> YearData { get; } = [];
    public ObservableCollection<PieSliceViewModel> PieSlices { get; } = [];
    public ObservableCollection<CategoryColorSetting> CategoryColors { get; } = [];
    public ObservableCollection<string> ColorPaletteOptions { get; } = new(DistinctColors);
    public ObservableCollection<BudgetPeriodSetting> BudgetPeriods { get; } = [];
    public ObservableCollection<int> BudgetYearOptions { get; } = [];

    [ObservableProperty]
    private string selectedPage = "Overview";

    [ObservableProperty]
    private int currentMonthIndex = DateTime.Now.Month - 1;

    [ObservableProperty]
    private int currentYear = DateTime.Now.Year;

    [ObservableProperty]
    private string defaultMonthlyBudgetInput = string.Empty;

    [ObservableProperty]
    private string monthlyIncomeInput = string.Empty;

    [ObservableProperty]
    private int selectedBudgetYear = DateTime.Now.Year;

    [ObservableProperty]
    private int selectedBudgetMonthIndex = DateTime.Now.Month - 1;

    [ObservableProperty]
    private string planAmountInput = string.Empty;

    [ObservableProperty]
    private string selectedCategory = "Bolig";

    [ObservableProperty]
    private string selectedFrequency = "Månedligt";

    [ObservableProperty]
    private int selectedAllocationMonthIndex = DateTime.Now.Month - 1;

    [ObservableProperty]
    private string newCategoryName = string.Empty;

    [ObservableProperty]
    private string selectedCategoryToRemove = string.Empty;

    [ObservableProperty]
    private CategoryColorSetting? selectedCategoryColorSetting;

    [ObservableProperty]
    private bool isColorPaletteOpen;

    [ObservableProperty]
    private bool isMonthlyBudgetLocked;

    [ObservableProperty]
    private bool isDefaultMonthlyBudgetLocked;

    [ObservableProperty]
    private string statusMessage = "Tilføj budgetposter for at planlægge måneden.";

    public MainWindowViewModel()
    {
        Plans.CollectionChanged += Plans_CollectionChanged;
        YearData.CollectionChanged += (_, _) => OnPropertyChanged(nameof(YearlyTotal));

        for (var year = DateTime.Now.Year - 1; year <= DateTime.Now.Year + 5; year++)
            BudgetYearOptions.Add(year);

        for (var i = 0; i < MonthOptionsInternal.Length; i++)
        {
            MonthSelections.Add(new MonthSelectionItem
            {
                MonthIndex = i,
                MonthName = MonthOptionsInternal[i]
            });
        }

        EnsureCategoryColorSettings();
        LoadDefaultBudgetPeriod();
        LoadSelectedBudgetPeriod();
        GeneratePieSlices();
        GenerateYearData();
    }

    public string CurrentMonthLabel => new DateTime(CurrentYear, CurrentMonthIndex + 1, 1).ToString("MMMM yyyy", new CultureInfo("da-DK"));

    public decimal DefaultMonthlyBudget => GetDefaultBudgetAmount();
    public decimal MonthlyIncome => GetBudgetAmountForPeriod(SelectedBudgetYear, SelectedBudgetMonthIndex);
    public decimal CurrentPeriodBudget => GetBudgetAmountForPeriod(CurrentYear, CurrentMonthIndex);
    public decimal TotalPlanned => GetCategoryTotalsForPeriod(CurrentYear, CurrentMonthIndex).Sum(item => item.Amount);
    public decimal RemainingBudget => CurrentPeriodBudget - TotalPlanned;
    public int PlanCount => Plans.Count;
    public decimal YearlyTotal => Enumerable.Range(0, 12).Sum(monthIndex => GetBudgetAmountForPeriod(CurrentYear, monthIndex));
    public bool HasPieData => PieSlices.Count > 0;
    public bool HasNoPieData => !HasPieData;

    public bool IsOverviewPage => SelectedPage == "Overview";
    public bool IsPlansPage => SelectedPage == "Plans" || SelectedPage == "Budget";
    public bool IsExistingPage => SelectedPage == "Existing" || SelectedPage == "Year";
    public bool IsBudgetPage => IsPlansPage;
    public bool IsYearPage => IsExistingPage;
    public bool IsSettingsPage => SelectedPage == "Settings";
    public bool IsCustomMonthsFrequency => SelectedFrequency == "Valgte måneder";
    public bool CanEditDefaultMonthlyBudget => !IsDefaultMonthlyBudgetLocked;
    public bool CanEditMonthlyBudget => !IsMonthlyBudgetLocked;
    public bool CanEditSettings => !IsColorPaletteOpen;
    public double SettingsContentOpacity => IsColorPaletteOpen ? 0.35 : 1.0;

    public string SelectedBudgetPeriodLabel => new DateTime(SelectedBudgetYear, SelectedBudgetMonthIndex + 1, 1).ToString("MMMM yyyy", new CultureInfo("da-DK"));
    public string CurrentBudgetPeriodLabel => new DateTime(CurrentYear, CurrentMonthIndex + 1, 1).ToString("MMMM yyyy", new CultureInfo("da-DK"));
    public string CurrentBudgetDistributionTitle => "Budget fordeling";
    public string SelectedPeriodBudgetTitle => $"Budget for {SelectedBudgetPeriodLabel}";
    public decimal SelectedPeriodBudget => GetBudgetAmountForPeriod(SelectedBudgetYear, SelectedBudgetMonthIndex);
    public string SelectedPeriodBudgetDisplay => FormatCurrency(SelectedPeriodBudget);
    public string CurrentPeriodBudgetTitle => $"Budget for {CurrentBudgetPeriodLabel}";
    public string AllocatedForCurrentPeriodTitle => $"Afsat i alt for {CurrentBudgetPeriodLabel}";
    public string AllocatedForCurrentPeriodDisplay => FormatCurrency(TotalPlanned);

    public List<string> RemovableCategories => Categories
        .Where(category => !StandardCategories.Any(std => string.Equals(std, category, StringComparison.OrdinalIgnoreCase)))
        .ToList();

    public List<BudgetCategoryPlan> FilteredPlans => Plans
        .Where(plan =>
            (plan.AllocationYear == 0 && plan.AllocationMonthIndex == -1) ||
            (plan.AllocationYear == SelectedBudgetYear && plan.AllocationMonthIndex == SelectedBudgetMonthIndex))
        .OrderByDescending(plan => plan.Amount)
        .ToList();

    public bool HasFilteredPlans => FilteredPlans.Count > 0;
    public bool HasNoFilteredPlans => !HasFilteredPlans;

    public string SelectedCategoryColorTitle => SelectedCategoryColorSetting is null
        ? "Vælg farve"
        : $"Vælg farve for {SelectedCategoryColorSetting.Category}";

    public string TotalPlannedDisplay => FormatCurrency(TotalPlanned);
    public string RemainingBudgetDisplay => FormatCurrency(RemainingBudget);
    public string MonthlyIncomeDisplay => FormatCurrency(MonthlyIncome);
    public string CurrentPeriodBudgetDisplay => FormatCurrency(CurrentPeriodBudget);
    public string TotalAllocatedDisplay => FormatCurrency(TotalPlanned);
    public string YearlyTotalDisplay => FormatCurrency(YearlyTotal);
    public bool IsBudgetExceeded => TotalPlanned > CurrentPeriodBudget;
    public string BudgetExceededMessage => IsBudgetExceeded
        ? $"Du har overskredet budgettet for {new DateTime(CurrentYear, CurrentMonthIndex + 1, 1).ToString("MMMM", new CultureInfo("da-DK"))} med {FormatCurrency(TotalPlanned - CurrentPeriodBudget)}."
        : string.Empty;

    partial void OnSelectedPageChanged(string value)
    {
        OnPropertyChanged(nameof(IsOverviewPage));
        OnPropertyChanged(nameof(IsPlansPage));
        OnPropertyChanged(nameof(IsExistingPage));
        OnPropertyChanged(nameof(IsBudgetPage));
        OnPropertyChanged(nameof(IsYearPage));
        OnPropertyChanged(nameof(IsSettingsPage));
    }

    partial void OnDefaultMonthlyBudgetInputChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            RemoveBudgetOverride(0, -1);
        else if (TryParseDecimal(value, out var amount))
            UpsertBudgetPeriod(0, -1, amount);

        OnPropertyChanged(nameof(DefaultMonthlyBudget));
        OnPropertyChanged(nameof(MonthlyIncome));
        OnPropertyChanged(nameof(MonthlyIncomeDisplay));
        OnPropertyChanged(nameof(SelectedPeriodBudget));
        OnPropertyChanged(nameof(SelectedPeriodBudgetDisplay));
        OnPropertyChanged(nameof(CurrentPeriodBudget));
        OnPropertyChanged(nameof(CurrentPeriodBudgetDisplay));
        OnPropertyChanged(nameof(AllocatedForCurrentPeriodDisplay));
        OnPropertyChanged(nameof(YearlyTotal));
        OnPropertyChanged(nameof(YearlyTotalDisplay));
        OnPropertyChanged(nameof(RemainingBudget));
        OnPropertyChanged(nameof(RemainingBudgetDisplay));
        OnPropertyChanged(nameof(IsBudgetExceeded));
        OnPropertyChanged(nameof(BudgetExceededMessage));
        GeneratePieSlices();
        GenerateYearData();
    }

    partial void OnMonthlyIncomeInputChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            RemoveBudgetOverride(SelectedBudgetYear, SelectedBudgetMonthIndex);
        else if (TryParseDecimal(value, out var amount))
            UpsertBudgetPeriod(SelectedBudgetYear, SelectedBudgetMonthIndex, amount);

        OnPropertyChanged(nameof(MonthlyIncome));
        OnPropertyChanged(nameof(MonthlyIncomeDisplay));
        OnPropertyChanged(nameof(SelectedPeriodBudget));
        OnPropertyChanged(nameof(SelectedPeriodBudgetDisplay));
        OnPropertyChanged(nameof(CurrentPeriodBudget));
        OnPropertyChanged(nameof(CurrentPeriodBudgetDisplay));
        OnPropertyChanged(nameof(AllocatedForCurrentPeriodDisplay));
        OnPropertyChanged(nameof(RemainingBudget));
        OnPropertyChanged(nameof(RemainingBudgetDisplay));
        OnPropertyChanged(nameof(IsBudgetExceeded));
        OnPropertyChanged(nameof(BudgetExceededMessage));
        GeneratePieSlices();
        GenerateYearData();
    }

    partial void OnSelectedBudgetYearChanged(int value)
    {
        LoadSelectedBudgetPeriod();
        OnPropertyChanged(nameof(SelectedBudgetPeriodLabel));
        OnPropertyChanged(nameof(SelectedPeriodBudgetTitle));
        OnPropertyChanged(nameof(SelectedPeriodBudget));
        OnPropertyChanged(nameof(SelectedPeriodBudgetDisplay));
        OnPropertyChanged(nameof(FilteredPlans));
        OnPropertyChanged(nameof(HasFilteredPlans));
        OnPropertyChanged(nameof(HasNoFilteredPlans));
    }

    partial void OnSelectedBudgetMonthIndexChanged(int value)
    {
        LoadSelectedBudgetPeriod();
        OnPropertyChanged(nameof(SelectedBudgetPeriodLabel));
        OnPropertyChanged(nameof(SelectedPeriodBudgetTitle));
        OnPropertyChanged(nameof(SelectedPeriodBudget));
        OnPropertyChanged(nameof(SelectedPeriodBudgetDisplay));
        OnPropertyChanged(nameof(FilteredPlans));
        OnPropertyChanged(nameof(HasFilteredPlans));
        OnPropertyChanged(nameof(HasNoFilteredPlans));
    }

    partial void OnCurrentMonthIndexChanged(int value)
    {
        OnPropertyChanged(nameof(CurrentMonthLabel));
        OnPropertyChanged(nameof(CurrentBudgetPeriodLabel));
        OnPropertyChanged(nameof(CurrentPeriodBudgetTitle));
        OnPropertyChanged(nameof(AllocatedForCurrentPeriodTitle));
        OnPropertyChanged(nameof(CurrentPeriodBudget));
        OnPropertyChanged(nameof(CurrentPeriodBudgetDisplay));
        OnPropertyChanged(nameof(TotalPlanned));
        OnPropertyChanged(nameof(AllocatedForCurrentPeriodDisplay));
        OnPropertyChanged(nameof(RemainingBudget));
        OnPropertyChanged(nameof(TotalPlannedDisplay));
        OnPropertyChanged(nameof(RemainingBudgetDisplay));
        OnPropertyChanged(nameof(IsBudgetExceeded));
        OnPropertyChanged(nameof(BudgetExceededMessage));
        GeneratePieSlices();
        GenerateYearData();
    }

    partial void OnSelectedAllocationMonthIndexChanged(int value) => GeneratePieSlices();
    partial void OnSelectedFrequencyChanged(string value) => OnPropertyChanged(nameof(IsCustomMonthsFrequency));
    partial void OnIsMonthlyBudgetLockedChanged(bool value) => OnPropertyChanged(nameof(CanEditMonthlyBudget));
    partial void OnIsDefaultMonthlyBudgetLockedChanged(bool value) => OnPropertyChanged(nameof(CanEditDefaultMonthlyBudget));
    partial void OnIsColorPaletteOpenChanged(bool value)
    {
        OnPropertyChanged(nameof(CanEditSettings));
        OnPropertyChanged(nameof(SettingsContentOpacity));
    }

    partial void OnSelectedCategoryColorSettingChanged(CategoryColorSetting? value)
    {
        OnPropertyChanged(nameof(IsColorPaletteOpen));
        OnPropertyChanged(nameof(SelectedCategoryColorTitle));
    }

    [RelayCommand]
    private void SaveMonthlyBudget()
    {
        if (MonthlyIncome <= 0)
        {
            StatusMessage = "Indtast et gyldigt budget for den valgte måned først.";
            return;
        }

        UpsertBudgetPeriod(SelectedBudgetYear, SelectedBudgetMonthIndex, MonthlyIncome);
        IsMonthlyBudgetLocked = true;
        StatusMessage = $"Budget gemt for {SelectedBudgetPeriodLabel}.";
    }

    [RelayCommand]
    private void UnlockMonthlyBudget()
    {
        IsMonthlyBudgetLocked = false;
        StatusMessage = $"Budget for {SelectedBudgetPeriodLabel} kan nu redigeres.";
    }

    [RelayCommand]
    private void SaveDefaultMonthlyBudget()
    {
        if (DefaultMonthlyBudget <= 0)
        {
            StatusMessage = "Indtast et gyldigt standardbudget først.";
            return;
        }

        UpsertBudgetPeriod(0, -1, DefaultMonthlyBudget);
        IsDefaultMonthlyBudgetLocked = true;
        StatusMessage = "Standardbudget gemt.";
    }

    [RelayCommand]
    private void UnlockDefaultMonthlyBudget()
    {
        IsDefaultMonthlyBudgetLocked = false;
        StatusMessage = "Standardbudget kan nu redigeres.";
    }

    [RelayCommand]
    private void Navigate(string page) => SelectedPage = page;

    [RelayCommand]
    private void PreviousMonth()
    {
        CurrentMonthIndex--;

        if (CurrentMonthIndex < 0)
        {
            CurrentMonthIndex = 11;
            CurrentYear--;
        }

        RefreshDateDependentState();
    }

    [RelayCommand]
    private void NextMonth()
    {
        CurrentMonthIndex++;

        if (CurrentMonthIndex > 11)
        {
            CurrentMonthIndex = 0;
            CurrentYear++;
        }

        RefreshDateDependentState();
    }

    [RelayCommand]
    private void PreviousYear()
    {
        CurrentYear--;
        RefreshDateDependentState();
    }

    [RelayCommand]
    private void NextYear()
    {
        CurrentYear++;
        RefreshDateDependentState();
    }

    [RelayCommand]
    private void PreviousBudgetMonth()
    {
        SelectedBudgetMonthIndex--;

        if (SelectedBudgetMonthIndex < 0)
        {
            SelectedBudgetMonthIndex = 11;
            SelectedBudgetYear--;
        }
    }

    [RelayCommand]
    private void NextBudgetMonth()
    {
        SelectedBudgetMonthIndex++;

        if (SelectedBudgetMonthIndex > 11)
        {
            SelectedBudgetMonthIndex = 0;
            SelectedBudgetYear++;
        }
    }

    [RelayCommand]
    private void PreviousBudgetYear()
    {
        SelectedBudgetYear--;
    }

    [RelayCommand]
    private void NextBudgetYear()
    {
        SelectedBudgetYear++;
    }

    [RelayCommand]
    private void AddPlan()
    {
        if (string.IsNullOrWhiteSpace(SelectedCategory))
        {
            StatusMessage = "Vælg en kategori først.";
            return;
        }

        var amount = ParseDecimal(PlanAmountInput);
        if (amount <= 0)
        {
            StatusMessage = "Indtast et gyldigt beløb.";
            return;
        }

        if (SelectedFrequency == "Månedligt")
        {
            AddOrMergePlan(SelectedCategory, amount, SelectedFrequency, 0, -1);

            Expenses.Add(new Expense
            {
                Name = $"{SelectedCategory} ({SelectedFrequency})",
                Category = SelectedCategory,
                Frequency = SelectedFrequency,
                Amount = amount,
                AllocationYear = 0,
                AllocationMonthIndex = -1,
                DateLabel = "Standard"
            });

            StatusMessage = "Budgetpost tilføjet.";
        }
        else
        {
            var selectedMonths = MonthSelections.Where(month => month.IsSelected).Select(month => month.MonthIndex).ToList();

            if (selectedMonths.Count == 0)
            {
                StatusMessage = "Vælg mindst én måned for Valgte måneder.";
                return;
            }

            foreach (var monthIndex in selectedMonths)
            {
                AddOrMergePlan(SelectedCategory, amount, SelectedFrequency, SelectedBudgetYear, monthIndex);

                Expenses.Add(new Expense
                {
                    Name = $"{SelectedCategory} ({SelectedFrequency})",
                    Category = SelectedCategory,
                    Frequency = SelectedFrequency,
                    Amount = amount,
                    AllocationYear = SelectedBudgetYear,
                    AllocationMonthIndex = monthIndex,
                    DateLabel = $"{MonthOptionsInternal[monthIndex]} {SelectedBudgetYear}"
                });
            }

            foreach (var month in MonthSelections)
                month.IsSelected = false;

            StatusMessage = "Budgetposter tilføjet for valgte måneder.";
        }

        PlanAmountInput = string.Empty;
        OnPropertyChanged(nameof(FilteredPlans));
        OnPropertyChanged(nameof(HasFilteredPlans));
        OnPropertyChanged(nameof(HasNoFilteredPlans));
        RefreshComputedValues();
    }

    [RelayCommand]
    private void RemovePlan(BudgetCategoryPlan? plan)
    {
        if (plan is null)
            return;

        plan.PropertyChanged -= Plan_PropertyChanged;
        Plans.Remove(plan);
        StatusMessage = "Budgetpost fjernet.";
        OnPropertyChanged(nameof(FilteredPlans));
        OnPropertyChanged(nameof(HasFilteredPlans));
        OnPropertyChanged(nameof(HasNoFilteredPlans));
        RefreshComputedValues();
    }

    [RelayCommand]
    private void AddCategory()
    {
        var name = NewCategoryName.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            StatusMessage = "Skriv et kategorinavn først.";
            return;
        }

        if (Categories.Any(c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase)))
        {
            StatusMessage = "Kategorien findes allerede.";
            return;
        }

        Categories.Add(name);
        EnsureCategoryColorSettings();
        OnPropertyChanged(nameof(RemovableCategories));
        SelectedCategory = name;
        NewCategoryName = string.Empty;
        StatusMessage = "Kategori tilføjet.";
        GeneratePieSlices();
    }

    [RelayCommand]
    private void RemoveCategory()
    {
        var category = SelectedCategoryToRemove?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(category))
        {
            StatusMessage = "Vælg en kategori, der skal fjernes.";
            return;
        }

        if (StandardCategories.Any(c => string.Equals(c, category, StringComparison.OrdinalIgnoreCase)))
        {
            StatusMessage = "Standardkategorier kan ikke slettes.";
            return;
        }

        if (Plans.Any(p => string.Equals(p.Category, category, StringComparison.OrdinalIgnoreCase)))
        {
            StatusMessage = "Fjern eller flyt budgetposter i kategorien først.";
            return;
        }

        var existing = Categories.FirstOrDefault(c => string.Equals(c, category, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            StatusMessage = "Kategorien blev ikke fundet.";
            return;
        }

        Categories.Remove(existing);
        OnPropertyChanged(nameof(RemovableCategories));

        var colorSetting = CategoryColors.FirstOrDefault(c => string.Equals(c.Category, existing, StringComparison.OrdinalIgnoreCase));
        if (colorSetting is not null)
            CategoryColors.Remove(colorSetting);

        if (string.Equals(SelectedCategory, existing, StringComparison.OrdinalIgnoreCase))
            SelectedCategory = Categories.FirstOrDefault() ?? string.Empty;

        SelectedCategoryToRemove = string.Empty;
        StatusMessage = "Kategori fjernet.";
        GeneratePieSlices();
    }

    [RelayCommand]
    private void SaveCategoryColor(CategoryColorSetting? setting)
    {
        if (setting is null)
            return;

        var value = setting.ColorHex.Trim();

        if (!HexColorRegex.IsMatch(value))
        {
            StatusMessage = $"Ugyldig farve for {setting.Category}. Brug fx #4E86FF.";
            return;
        }

        setting.ColorHex = value.ToUpperInvariant();
        StatusMessage = $"Farve opdateret for {setting.Category}.";
        GeneratePieSlices();
        GenerateYearData();
    }

    [RelayCommand]
    private void OpenColorPalette(CategoryColorSetting? setting)
    {
        SelectedCategoryColorSetting = setting;
        IsColorPaletteOpen = setting is not null;
    }

    [RelayCommand]
    private void CloseColorPalette()
    {
        IsColorPaletteOpen = false;
        SelectedCategoryColorSetting = null;
    }

    [RelayCommand]
    private void PickPaletteColor(string? colorHex)
    {
        if (SelectedCategoryColorSetting is null || string.IsNullOrWhiteSpace(colorHex))
            return;

        SelectedCategoryColorSetting.ColorHex = colorHex;
        StatusMessage = $"Farve opdateret for {SelectedCategoryColorSetting.Category}.";
        GeneratePieSlices();
        GenerateYearData();
        CloseColorPalette();
    }

    private void EnsureCategoryColorSettings()
    {
        for (var i = 0; i < Categories.Count; i++)
        {
            var category = Categories[i];
            var existing = CategoryColors.FirstOrDefault(c => string.Equals(c.Category, category, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
                continue;

            CategoryColors.Add(new CategoryColorSetting
            {
                Category = category,
                ColorHex = GetDefaultColorForCategory(category, i)
            });
        }

        var toRemove = CategoryColors.Where(c => !Categories.Any(cat => string.Equals(cat, c.Category, StringComparison.OrdinalIgnoreCase))).ToList();
        foreach (var item in toRemove)
            CategoryColors.Remove(item);
    }

    private static string GetDefaultColorForCategory(string category, int index)
    {
        if (DefaultCategoryColors.TryGetValue(category, out var mapped))
            return mapped;

        return DistinctColors[index % DistinctColors.Length];
    }

    private string GetCategoryColor(string category, int fallbackIndex)
    {
        var custom = CategoryColors.FirstOrDefault(c => string.Equals(c.Category, category, StringComparison.OrdinalIgnoreCase));
        if (custom is not null && HexColorRegex.IsMatch(custom.ColorHex))
            return custom.ColorHex;

        return GetDefaultColorForCategory(category, fallbackIndex);
    }

    private void RefreshDateDependentState()
    {
        OnPropertyChanged(nameof(CurrentMonthLabel));
        OnPropertyChanged(nameof(CurrentBudgetPeriodLabel));
        OnPropertyChanged(nameof(CurrentPeriodBudgetTitle));
        OnPropertyChanged(nameof(AllocatedForCurrentPeriodTitle));
        OnPropertyChanged(nameof(CurrentPeriodBudget));
        OnPropertyChanged(nameof(CurrentPeriodBudgetDisplay));
        OnPropertyChanged(nameof(TotalPlanned));
        OnPropertyChanged(nameof(AllocatedForCurrentPeriodDisplay));
        OnPropertyChanged(nameof(RemainingBudget));
        OnPropertyChanged(nameof(TotalPlannedDisplay));
        OnPropertyChanged(nameof(RemainingBudgetDisplay));
        OnPropertyChanged(nameof(IsBudgetExceeded));
        OnPropertyChanged(nameof(BudgetExceededMessage));
        GeneratePieSlices();
        GenerateYearData();
    }

    private void Plans_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (var item in e.NewItems.OfType<BudgetCategoryPlan>())
                item.PropertyChanged += Plan_PropertyChanged;
        }

        if (e.OldItems is not null)
        {
            foreach (var item in e.OldItems.OfType<BudgetCategoryPlan>())
                item.PropertyChanged -= Plan_PropertyChanged;
        }

        OnPropertyChanged(nameof(FilteredPlans));
        OnPropertyChanged(nameof(HasFilteredPlans));
        OnPropertyChanged(nameof(HasNoFilteredPlans));
        RefreshComputedValues();
    }

    private void Plan_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(FilteredPlans));
        OnPropertyChanged(nameof(HasFilteredPlans));
        OnPropertyChanged(nameof(HasNoFilteredPlans));
        RefreshComputedValues();
    }

    private void RefreshComputedValues()
    {
        OnPropertyChanged(nameof(TotalPlanned));
        OnPropertyChanged(nameof(AllocatedForCurrentPeriodDisplay));
        OnPropertyChanged(nameof(RemainingBudget));
        OnPropertyChanged(nameof(PlanCount));
        OnPropertyChanged(nameof(TotalPlannedDisplay));
        OnPropertyChanged(nameof(RemainingBudgetDisplay));
        OnPropertyChanged(nameof(IsBudgetExceeded));
        OnPropertyChanged(nameof(BudgetExceededMessage));
        GeneratePieSlices();
        GenerateYearData();
    }

    private decimal GetPlannedAmountForMonth(BudgetCategoryPlan plan, int year, int monthIndex)
    {
        if (plan.AllocationYear != 0 && plan.AllocationYear != year)
            return 0m;

        return plan.Frequency switch
        {
            "Månedligt" => plan.Amount,
            "Valgte måneder" => plan.AllocationMonthIndex == monthIndex ? plan.Amount : 0m,
            _ => plan.Amount
        };
    }

    private List<(string Category, decimal Amount)> GetCategoryTotalsForPeriod(int year, int monthIndex)
    {
        return Plans
            .Where(plan => plan.AllocationYear == 0 || plan.AllocationYear == year)
            .GroupBy(plan => plan.Category)
            .Select(group => (Category: group.Key, Amount: group.Sum(plan => GetPlannedAmountForMonth(plan, year, monthIndex))))
            .Where(item => item.Amount > 0)
            .OrderByDescending(item => item.Amount)
            .ToList();
    }

    private decimal GetDefaultBudgetAmount()
    {
        return BudgetPeriods.FirstOrDefault(period => period.Year == 0 && period.MonthIndex == -1)?.Amount ?? 0m;
    }

    private decimal GetBudgetAmountForPeriod(int year, int monthIndex)
    {
        var overrideBudget = BudgetPeriods.FirstOrDefault(period => period.Year == year && period.MonthIndex == monthIndex)?.Amount;
        return overrideBudget ?? GetDefaultBudgetAmount();
    }

    private void UpsertBudgetPeriod(int year, int monthIndex, decimal amount)
    {
        var existing = BudgetPeriods.FirstOrDefault(period => period.Year == year && period.MonthIndex == monthIndex);

        if (existing is null)
        {
            BudgetPeriods.Add(new BudgetPeriodSetting
            {
                Year = year,
                MonthIndex = monthIndex,
                Amount = amount
            });
            return;
        }

        existing.Amount = amount;
    }

    private void RemoveBudgetOverride(int year, int monthIndex)
    {
        var existing = BudgetPeriods.FirstOrDefault(period => period.Year == year && period.MonthIndex == monthIndex);
        if (existing is null)
            return;

        BudgetPeriods.Remove(existing);
    }

    private void LoadDefaultBudgetPeriod()
    {
        var defaultBudget = GetDefaultBudgetAmount();
        DefaultMonthlyBudgetInput = defaultBudget > 0 ? defaultBudget.ToString("0.##", CultureInfo.GetCultureInfo("da-DK")) : string.Empty;
        IsDefaultMonthlyBudgetLocked = defaultBudget > 0;
    }

    private void LoadSelectedBudgetPeriod()
    {
        var overrideBudget = BudgetPeriods.FirstOrDefault(period => period.Year == SelectedBudgetYear && period.MonthIndex == SelectedBudgetMonthIndex)?.Amount;
        MonthlyIncomeInput = overrideBudget?.ToString("0.##", CultureInfo.GetCultureInfo("da-DK")) ?? string.Empty;
        IsMonthlyBudgetLocked = overrideBudget.HasValue;

        OnPropertyChanged(nameof(CanEditMonthlyBudget));
        OnPropertyChanged(nameof(SelectedPeriodBudgetTitle));
        OnPropertyChanged(nameof(SelectedPeriodBudget));
        OnPropertyChanged(nameof(SelectedPeriodBudgetDisplay));
        OnPropertyChanged(nameof(CurrentPeriodBudget));
        OnPropertyChanged(nameof(CurrentPeriodBudgetDisplay));
    }

    private static bool TryParseDecimal(string input, out decimal value)
    {
        if (decimal.TryParse(input, NumberStyles.Number, new CultureInfo("da-DK"), out value))
            return true;

        if (decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture, out value))
            return true;

        value = 0m;
        return false;
    }

    private void GeneratePieSlices()
    {
        PieSlices.Clear();

        var monthlyMaxBudget = CurrentPeriodBudget;
        if (monthlyMaxBudget <= 0)
        {
            OnPropertyChanged(nameof(HasPieData));
            OnPropertyChanged(nameof(HasNoPieData));
            return;
        }

        var grouped = GetCategoryTotalsForPeriod(CurrentYear, CurrentMonthIndex);
        var totalPlanned = grouped.Sum(x => x.Amount);

        if (totalPlanned <= 0)
        {
            OnPropertyChanged(nameof(HasPieData));
            OnPropertyChanged(nameof(HasNoPieData));
            return;
        }

        var geometryTotal = totalPlanned > monthlyMaxBudget ? totalPlanned : monthlyMaxBudget;

        const double centerX = 140;
        const double centerY = 140;
        const double radius = 120;
        var startAngle = -90d;

        for (var i = 0; i < grouped.Count; i++)
        {
            var item = grouped[i];
            var percentage = (double)(item.Amount / monthlyMaxBudget) * 100d;
            var sweep = 360d * (double)(item.Amount / geometryTotal);

            PieSlices.Add(new PieSliceViewModel
            {
                Category = item.Category,
                Amount = item.Amount,
                Percentage = percentage,
                FillColor = GetCategoryColor(item.Category, i),
                PathData = BuildSlicePath(centerX, centerY, radius, startAngle, sweep)
            });

            startAngle += sweep;
        }

        OnPropertyChanged(nameof(HasPieData));
        OnPropertyChanged(nameof(HasNoPieData));
        OnPropertyChanged(nameof(IsBudgetExceeded));
        OnPropertyChanged(nameof(BudgetExceededMessage));
    }

    private static string BuildSlicePath(double cx, double cy, double r, double startAngle, double sweepAngle)
    {
        if (sweepAngle >= 359.99)
        {
            return FormattableString.Invariant($"M {cx} {cy - r} A {r} {r} 0 1 1 {cx} {cy + r} A {r} {r} 0 1 1 {cx} {cy - r} Z");
        }

        var startRad = DegreesToRadians(startAngle);
        var endRad = DegreesToRadians(startAngle + sweepAngle);

        var x1 = cx + r * Math.Cos(startRad);
        var y1 = cy + r * Math.Sin(startRad);
        var x2 = cx + r * Math.Cos(endRad);
        var y2 = cy + r * Math.Sin(endRad);
        var largeArc = sweepAngle > 180 ? 1 : 0;

        return FormattableString.Invariant($"M {cx} {cy} L {x1} {y1} A {r} {r} 0 {largeArc} 1 {x2} {y2} Z");
    }

    private static double DegreesToRadians(double degrees) => Math.PI * degrees / 180d;

    private void GenerateYearData()
    {
        YearData.Clear();

        var maxBudget = Enumerable.Range(0, 12)
            .Select(monthIndex => GetCategoryTotalsForPeriod(CurrentYear, monthIndex).Sum(item => item.Amount))
            .DefaultIfEmpty(1m)
            .Max();

        if (maxBudget <= 0)
            maxBudget = 1m;

        for (var month = 1; month <= 12; month++)
        {
            var monthIndex = month - 1;
            var monthlyCategoryTotals = GetCategoryTotalsForPeriod(CurrentYear, monthIndex);
            var monthlyBudget = GetBudgetAmountForPeriod(CurrentYear, monthIndex);
            var monthlyAllocated = monthlyCategoryTotals.Sum(item => item.Amount);

            var summary = new YearMonthSummary
            {
                MonthLabel = new DateTime(CurrentYear, month, 1).ToString("MMM", new CultureInfo("da-DK")),
                Total = monthlyBudget,
                Budget = monthlyBudget,
                Allocated = monthlyAllocated,
                BarHeight = monthlyAllocated <= 0 ? 16 : Math.Max(16, (double)(monthlyAllocated / maxBudget * 180m))
            };

            foreach (var item in monthlyCategoryTotals)
            {
                var height = monthlyAllocated <= 0
                    ? 0
                    : (double)item.Amount / (double)monthlyAllocated * summary.BarHeight;

                summary.Segments.Add(new YearMonthCategorySlice
                {
                    Category = item.Category,
                    Amount = item.Amount,
                    Height = height,
                    FillColor = GetCategoryColor(item.Category, summary.Segments.Count)
                });
            }

            YearData.Add(summary);
        }

        OnPropertyChanged(nameof(YearlyTotal));
        OnPropertyChanged(nameof(YearlyTotalDisplay));
    }

    private static decimal ParseDecimal(string input)
    {
        if (decimal.TryParse(input, NumberStyles.Number, new CultureInfo("da-DK"), out var daValue))
            return daValue;

        if (decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture, out var invariantValue))
            return invariantValue;

        return 0m;
    }

    private static string FormatCurrency(decimal amount)
    {
        return string.Format(new CultureInfo("da-DK"), "{0:N2} kr.", amount);
    }

    private void AddOrMergePlan(string category, decimal amount, string frequency, int year, int monthIndex)
    {
        var existing = Plans.FirstOrDefault(plan =>
            string.Equals(plan.Category, category, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(plan.Frequency, frequency, StringComparison.OrdinalIgnoreCase) &&
            plan.AllocationYear == year &&
            (frequency == "Månedligt" || plan.AllocationMonthIndex == monthIndex));

        if (existing is not null)
        {
            existing.Amount += amount;
            return;
        }

        var plan = new BudgetCategoryPlan
        {
            Category = category,
            Amount = amount,
            Frequency = frequency,
            AllocationYear = year,
            AllocationMonthIndex = monthIndex
        };

        plan.PropertyChanged += Plan_PropertyChanged;
        Plans.Add(plan);
    }
}
