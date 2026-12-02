using System.Globalization;
using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.ApplicationModel.DataTransfer;

namespace Energize.Pages;

public sealed partial class ProfilePage : Page
{
    private readonly Dictionary<string, NumberBox> _microBoxes = new(StringComparer.Ordinal);
    private bool _loading;

    private static readonly IReadOnlyDictionary<string, double> WeightTargetFactors =
        new Dictionary<string, double>
        {
            ["strong_loss"] = 0.80,
            ["moderate_loss"] = 0.85,
            ["slight_loss"] = 0.90,
            ["maintaining"] = 1.00,
            ["slight_gain"] = 1.10,
            ["moderate_gain"] = 1.15,
            ["strong_gain"] = 1.20
        };

    public ProfilePage()
    {
        InitializeComponent();
        ConfigureNumber(AgeBox, 0, 120, 1);
        ConfigureNumber(WeightBox, 0, 500, 1);
        ConfigureNumber(HeightBox, 0, 300, 1);
        ConfigureNumber(ProteinRatioBox, 0, 100, 1);
        ConfigureNumber(CarbsRatioBox, 0, 100, 1);
        ConfigureNumber(FatRatioBox, 0, 100, 1);
        ConfigureNumber(CaloriesTargetBox, 0, 20000, 10);
        ConfigureNumber(ProteinTargetBox, 0, 2000, 1);
        ConfigureNumber(CarbsTargetBox, 0, 2000, 1);
        ConfigureNumber(FatTargetBox, 0, 1000, 1);
        ConfigureNumber(DistributionCaloriesBox, 0, 20000, 10);
        ConfigureNumber(DistributionProteinRatioBox, 0, 100, 1);
        ConfigureNumber(DistributionCarbsRatioBox, 0, 100, 1);
        ConfigureNumber(DistributionFatRatioBox, 0, 100, 1);
        BuildMicroFields();
        Loaded += ProfilePage_Loaded;
        Unloaded += (_, _) => SaveProfile();
    }

    private void ProfilePage_Loaded(object sender, RoutedEventArgs e)
    {
        _loading = true;
        var profile = NutritionProfile.Load(AppServices.Database.GetBodyTargets());

        SetNumber(AgeBox, profile.Age);
        SetNumber(WeightBox, profile.Weight);
        SetNumber(HeightBox, profile.Height);
        SelectComboByTag(SexComboBox, profile.Sex);
        ActivitySlider.Value = Math.Clamp(profile.ActivityLevel, 1, 2);
        SelectComboByTag(WeightTargetComboBox, profile.WeightTarget);
        SetNumber(ProteinRatioBox, profile.ProteinRatio);
        SetNumber(CarbsRatioBox, profile.CarbsRatio);
        SetNumber(FatRatioBox, profile.FatRatio);
        SetNumber(CaloriesTargetBox, profile.CaloriesTarget);
        SetNumber(ProteinTargetBox, profile.ProteinTarget);
        SetNumber(CarbsTargetBox, profile.CarbsTarget);
        SetNumber(FatTargetBox, profile.FatTarget);
        SetNumber(DistributionCaloriesBox, profile.CaloriesTarget);
        SetNumber(DistributionProteinRatioBox, profile.ProteinRatio);
        SetNumber(DistributionCarbsRatioBox, profile.CarbsRatio);
        SetNumber(DistributionFatRatioBox, profile.FatRatio);

        foreach (var definition in MicroTargetCatalog.All)
        {
            if (_microBoxes.TryGetValue(definition.Key, out var box))
                SetNumber(box, profile.MicroTargets.GetValueOrDefault(definition.Key));
        }

        _loading = false;
        SaveStateText.Text = string.Empty;
        RefreshDerivedFields();
        UpdateCalculationAvailability();
    }

    private static void ConfigureNumber(NumberBox box, double minimum, double maximum, double smallChange)
    {
        box.Minimum = minimum;
        box.Maximum = maximum;
        box.SmallChange = smallChange;
    }
    private void BuildMicroFields()
    {
        foreach (var definition in MicroTargetCatalog.All)
        {
            var panel = definition.Group switch
            {
                "Vitamins" => VitaminsPanel,
                "Minerals" => MineralsPanel,
                _ => FatsAndOtherPanel
            };

            var row = new Grid
            {
                ColumnSpacing = 12,
                MinHeight = 40
            };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var labelStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Spacing = 1
            };
            labelStack.Children.Add(new TextBlock { Text = definition.Label });
            labelStack.Children.Add(new TextBlock
            {
                Text = definition.Unit,
                FontSize = 11,
                Opacity = 0.65
            });
            row.Children.Add(labelStack);

            var box = new NumberBox
            {
                Width = 170,
                Minimum = 0,
                Maximum = 1_000_000,
                SmallChange = 1,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            box.ValueChanged += (_, _) =>
            {
                if (_loading)
                    return;

                SaveProfile();
            };
            Grid.SetColumn(box, 1);
            row.Children.Add(box);

            panel.Children.Add(row);
            _microBoxes[definition.Key] = box;
        }
    }

    private void NumberBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading)
            return;

        _loading = true;
        if (sender == ProteinRatioBox)
            DistributionProteinRatioBox.Value = NormalizeNumber(ProteinRatioBox.Value);
        else if (sender == CarbsRatioBox)
            DistributionCarbsRatioBox.Value = NormalizeNumber(CarbsRatioBox.Value);
        else if (sender == FatRatioBox)
            DistributionFatRatioBox.Value = NormalizeNumber(FatRatioBox.Value);
        else if (sender == DistributionProteinRatioBox)
            ProteinRatioBox.Value = NormalizeNumber(DistributionProteinRatioBox.Value);
        else if (sender == DistributionCarbsRatioBox)
            CarbsRatioBox.Value = NormalizeNumber(DistributionCarbsRatioBox.Value);
        else if (sender == DistributionFatRatioBox)
            FatRatioBox.Value = NormalizeNumber(DistributionFatRatioBox.Value);
        else if (sender == CaloriesTargetBox)
            DistributionCaloriesBox.Value = NormalizeNumber(CaloriesTargetBox.Value);
        else if (sender == DistributionCaloriesBox)
            CaloriesTargetBox.Value = NormalizeNumber(DistributionCaloriesBox.Value);
        _loading = false;

        RefreshDerivedFields();
        UpdateCalculationAvailability();
        SaveProfile();
    }

    private void ComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
            return;

        UpdateCalculationAvailability();
        SaveProfile();
    }

    private void ActivitySlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loading || !IsLoaded)
            return;

        RefreshActivityDescription();
        UpdateCalculationAvailability();
        SaveProfile();
    }

    private void RefreshDerivedFields()
    {
        RefreshActivityDescription();
        UpdateRatioSum();
        RefreshEnergyDistribution();
    }

    private void RefreshActivityDescription()
    {
        var activity = Math.Round(Math.Clamp(ActivitySlider.Value, 1, 2), 2);
        ActivityValueText.Text = activity.ToString("0.00", CultureInfo.CurrentCulture);
        ActivityDescriptionText.Text = LocalizationService.GetActivityDescription(activity);
    }

    private void UpdateRatioSum()
    {
        var total = ToDouble(ProteinRatioBox.Value) + ToDouble(CarbsRatioBox.Value) + ToDouble(FatRatioBox.Value);
        RatioSumText.Text = $"Macro split total: {total:0.#}% of calories";
    }

    private void RefreshEnergyDistribution()
    {
        var calories = Math.Max(0, ToDouble(DistributionCaloriesBox.Value));
        var proteinRatio = Math.Max(0, ToDouble(DistributionProteinRatioBox.Value));
        var carbsRatio = Math.Max(0, ToDouble(DistributionCarbsRatioBox.Value));
        var fatRatio = Math.Max(0, ToDouble(DistributionFatRatioBox.Value));

        var proteinGrams = calories * proteinRatio / 100 / 4;
        var carbsGrams = calories * carbsRatio / 100 / 4;
        var fatGrams = calories * fatRatio / 100 / 9;

        EnergyProteinText.Text = $"{proteinRatio:0.#}% · {proteinGrams:0.#} g";
        EnergyCarbsText.Text = $"{carbsRatio:0.#}% · {carbsGrams:0.#} g";
        EnergyFatText.Text = $"{fatRatio:0.#}% · {fatGrams:0.#} g";
        EnergyProteinBar.Value = Math.Min(100, proteinRatio);
        EnergyCarbsBar.Value = Math.Min(100, carbsRatio);
        EnergyFatBar.Value = Math.Min(100, fatRatio);
        EnergySummaryText.Text = calories > 0
            ? $"A {calories:0} kcal target yields these macro amounts at the current split."
            : "Enter a total energy target to preview the macro amounts.";
    }

    private void UpdateCalculationAvailability()
    {
        var canCalculate = GetBodyValues(out _, out _, out _, out _);
        CalculateTargetsButton.IsEnabled = canCalculate;
        TargetRequirementsText.Visibility = canCalculate ? Visibility.Collapsed : Visibility.Visible;
        TargetRequirementsText.Text =
            "Enter age, weight and height, and choose female or male to use the calculator.";
    }

    private bool GetBodyValues(out int age, out int weight, out int height, out string sex)
    {
        age = ToNullableInt(AgeBox.Value) ?? 0;
        weight = ToNullableInt(WeightBox.Value) ?? 0;
        height = ToNullableInt(HeightBox.Value) ?? 0;
        sex = GetSelectedTag(SexComboBox);
        return age > 0 && weight > 0 && height > 0 && sex is "female" or "male";
    }

    private async void CalculateTargets_Click(object sender, RoutedEventArgs e)
    {
        if (!GetBodyValues(out var age, out var weight, out var height, out var sex))
            return;

        var activity = Math.Round(Math.Clamp(ActivitySlider.Value, 1, 2), 2);
        var weightTargetFactor = WeightTargetFactors.GetValueOrDefault(GetSelectedTag(WeightTargetComboBox), 1);
        var sexFactor = sex == "female" ? -161 : 5;
        var bmr = 10 * weight + 6.25 * height - 5 * age + sexFactor;
        var calories = Math.Round(bmr * activity * weightTargetFactor, 0);
        var protein = Math.Round(calories * Math.Max(0, ToDouble(ProteinRatioBox.Value)) / 100 / 4, 1);
        var carbs = Math.Round(calories * Math.Max(0, ToDouble(CarbsRatioBox.Value)) / 100 / 4, 1);
        var fat = Math.Round(calories * Math.Max(0, ToDouble(FatRatioBox.Value)) / 100 / 9, 1);

        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(new TextBlock
        {
            Text = "Mifflin-St Jeor estimate from your body values and activity level.",
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.75
        });
        content.Children.Add(CreateTargetPreviewRow("Calories", $"{calories:0} kcal"));
        content.Children.Add(CreateTargetPreviewRow("Protein", $"{protein:0.#} g"));
        content.Children.Add(CreateTargetPreviewRow("Carbs", $"{carbs:0.#} g"));
        content.Children.Add(CreateTargetPreviewRow("Fat", $"{fat:0.#} g"));
        content.Children.Add(new TextBlock
        {
            Text = "You can edit the values after applying them.",
            FontSize = 12,
            Opacity = 0.65,
            TextWrapping = TextWrapping.Wrap
        });

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Calculated nutrition targets",
            Content = content,
            PrimaryButtonText = "Apply",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowThemedAsync() != ContentDialogResult.Primary)
            return;

        _loading = true;
        CaloriesTargetBox.Value = calories;
        ProteinTargetBox.Value = protein;
        CarbsTargetBox.Value = carbs;
        FatTargetBox.Value = fat;
        DistributionCaloriesBox.Value = calories;
        _loading = false;

        RefreshDerivedFields();
        SaveProfile();
        StatusInfoBar.Title = "Nutrition targets applied.";
        StatusInfoBar.Severity = InfoBarSeverity.Success;
        StatusInfoBar.IsOpen = true;
    }

    private static Grid CreateTargetPreviewRow(string label, string value)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(new TextBlock { Text = label });
        var valueBlock = new TextBlock { Text = value, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        Grid.SetColumn(valueBlock, 1);
        row.Children.Add(valueBlock);
        return row;
    }

    private async void ShowCalculationInfo_Click(object sender, RoutedEventArgs e)
    {
        const string introduction =
            "The calculator uses the Mifflin-St Jeor equation to estimate basal metabolic rate. It is an approximation, not a medical assessment.";
        const string bmrHeading = "Basal metabolic rate";
        const string femaleFormula = "Females: (10 × weight kg) + (6.25 × height cm) − (5 × age) − 161";
        const string maleFormula = "Males: (10 × weight kg) + (6.25 × height cm) − (5 × age) + 5";
        const string energyFormula = "Daily energy = BMR × activity factor × weight-target factor.";
        const string macroFormula = "Macro targets: protein and carbs = kcal × ratio ÷ 4; fat = kcal × ratio ÷ 9.";
        const string allText = introduction + "\n\n" + bmrHeading + "\n" + femaleFormula + "\n" + maleFormula + "\n\n" + energyFormula + "\n" + macroFormula;

        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(CreateCalculationInfoText(introduction));
        content.Children.Add(new TextBlock
        {
            Text = bmrHeading,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontSize = 16,
            IsTextSelectionEnabled = true
        });
        content.Children.Add(CreateCalculationFormulaText(femaleFormula));
        content.Children.Add(CreateCalculationFormulaText(maleFormula));
        content.Children.Add(CreateCalculationInfoText(energyFormula));
        content.Children.Add(CreateCalculationInfoText(macroFormula));

        var copyButton = new Button
        {
            Content = "Copy details",
            HorizontalAlignment = HorizontalAlignment.Left
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(copyButton, "Copy calculation details");
        copyButton.Click += (_, _) =>
        {
            var data = new DataPackage();
            data.SetText(allText);
            Clipboard.SetContent(data);
            copyButton.Content = "Copied";
        };
        content.Children.Add(copyButton);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Information about calculation",
            Content = new ScrollViewer { Content = content },
            CloseButtonText = "OK",
            DefaultButton = ContentDialogButton.Close
        };

        await dialog.ShowThemedAsync();
    }

    private static TextBlock CreateCalculationInfoText(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        IsTextSelectionEnabled = true
    };

    private static TextBlock CreateCalculationFormulaText(string text) => new()
    {
        Text = text,
        FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"),
        TextWrapping = TextWrapping.Wrap,
        IsTextSelectionEnabled = true
    };
    private void SaveProfile()
    {
        if (_loading)
            return;

        try
        {
            var existing = AppServices.Database.GetBodyTargets();
            var profile = new NutritionProfile
            {
                Age = ToNullableInt(AgeBox.Value),
                Sex = GetSelectedTag(SexComboBox),
                Weight = ToNullableInt(WeightBox.Value),
                Height = ToNullableInt(HeightBox.Value),
                ActivityLevel = Math.Round(Math.Clamp(ActivitySlider.Value, 1, 2), 2),
                WeightTarget = GetSelectedTag(WeightTargetComboBox),
                ProteinRatio = ToDouble(ProteinRatioBox.Value),
                CarbsRatio = ToDouble(CarbsRatioBox.Value),
                FatRatio = ToDouble(FatRatioBox.Value),
                CaloriesTarget = ToDouble(CaloriesTargetBox.Value),
                ProteinTarget = ToDouble(ProteinTargetBox.Value),
                CarbsTarget = ToDouble(CarbsTargetBox.Value),
                FatTarget = ToDouble(FatTargetBox.Value)
            };

            foreach (var definition in MicroTargetCatalog.All)
                profile.MicroTargets[definition.Key] = ToDouble(_microBoxes[definition.Key].Value);

            AppServices.Database.SetBodyTargets(profile.ToJson(existing));
            SaveStateText.Text = "Saved";
        }
        catch (Exception ex)
        {
            SaveStateText.Text = "Could not save";
            StatusInfoBar.Title = ex.Message;
            StatusInfoBar.Severity = InfoBarSeverity.Error;
            StatusInfoBar.IsOpen = true;
        }
    }

    private static void SetNumber(NumberBox box, double? value)
    {
        box.Value = value is null ? double.NaN : value.Value;
    }

    private static double NormalizeNumber(double value) => double.IsNaN(value) ? 0 : value;

    private static double ToDouble(double value) => double.IsNaN(value) ? 0 : value;

    private static int? ToNullableInt(double value) => double.IsNaN(value) ? null : (int)Math.Round(value);

    private static string GetSelectedTag(ComboBox combo) =>
        (combo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? string.Empty;

    private static void SelectComboByTag(ComboBox combo, string tag)
    {
        foreach (var item in combo.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Tag?.ToString(), tag, StringComparison.Ordinal))
            {
                combo.SelectedItem = item;
                return;
            }
        }

        combo.SelectedIndex = 0;
    }
}
