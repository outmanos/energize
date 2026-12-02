using System.Globalization;
using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Controls;

public sealed partial class IntroductionDialog : ContentDialog
{
    private readonly bool _isReplay;
    private int _step;
    private bool _loading;

    public IntroductionDialog(bool isReplay = false)
    {
        InitializeComponent();
        _isReplay = isReplay;
        Title = "Introduction";
        CloseButtonText = isReplay ? "Close" : "Skip";

        IntroActivitySlider.Minimum = 1;
        IntroActivitySlider.Maximum = 2;
        IntroActivitySlider.StepFrequency = 0.1;
        ConfigureNumber(IntroAgeBox, 0, 120, 1);
        ConfigureNumber(IntroWeightBox, 0, 500, 1);
        ConfigureNumber(IntroHeightBox, 0, 300, 1);

        LoadExistingValues();
        UpdateStep();
    }

    private void LoadExistingValues()
    {
        _loading = true;
        var profile = NutritionProfile.Load(AppServices.Database.GetBodyTargets());
        IntroAgeBox.Value = profile.Age is null ? double.NaN : profile.Age.Value;
        IntroWeightBox.Value = profile.Weight is null ? double.NaN : profile.Weight.Value;
        IntroHeightBox.Value = profile.Height is null ? double.NaN : profile.Height.Value;
        IntroActivitySlider.Value = Math.Clamp(profile.ActivityLevel, 1, 2);
        SelectComboByTag(IntroSexComboBox, profile.Sex);
        SelectComboByTag(IntroWeightTargetComboBox, profile.WeightTarget);
        CiqualSourceToggle.IsOn = AppServices.CiqualSearchEnabled;
        SwissSourceToggle.IsOn = AppServices.SwissSearchEnabled;
        OpenFoodFactsSourceToggle.IsOn = AppServices.OpenFoodFactsSearchEnabled;
        IntroOffConsentCheckBox.IsChecked = OpenFoodFactsSourceToggle.IsOn;
        OffConsentCard.Visibility = OpenFoodFactsSourceToggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
        SourcesErrorText.Visibility = Visibility.Collapsed;
        _loading = false;
        UpdatePreview();
    }

    private void UpdateStep()
    {
        WelcomeStep.Visibility = Visibility.Collapsed;
        SourcesStep.Visibility = _step == 0 ? Visibility.Visible : Visibility.Collapsed;
        ProfileStep.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
        StepProgress.Value = _step + 1;
        PrimaryButtonText = _step == 1 ? "Finish" : "Continue";
        SecondaryButtonText = _step == 0 ? null : "Back";
    }

    private void Dialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (_step == 0 && OpenFoodFactsSourceToggle.IsOn && IntroOffConsentCheckBox.IsChecked != true)
        {
            SourcesErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
            return;
        }

        if (_step < 1)
        {
            args.Cancel = true;
            SourcesErrorText.Visibility = Visibility.Collapsed;
            _step++;
            UpdateStep();
            return;
        }

        try
        {
            SaveSources();
            SaveProfile();
            if (!_isReplay)
                AppServices.Database.SetCompletedIntroductionVersion(1);
        }
        catch
        {
            args.Cancel = true;
            IntroRequirementsText.Text = "Could not save your profile. Please try again.";
        }
    }

    private void Dialog_SecondaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        if (_step > 0)
        {
            _step--;
            UpdateStep();
        }
    }

    private void Dialog_CloseButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!_isReplay)
            AppServices.Database.SetCompletedIntroductionVersion(1);
    }

    private void OffSourceToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;

        OffConsentCard.Visibility = OpenFoodFactsSourceToggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
        SourcesErrorText.Visibility = Visibility.Collapsed;
        if (!OpenFoodFactsSourceToggle.IsOn)
            IntroOffConsentCheckBox.IsChecked = false;
    }

    private void IntroValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_loading)
            UpdatePreview();
    }

    private void IntroActivityChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_loading)
            return;

        IntroActivityValueText.Text = IntroActivitySlider.Value.ToString("0.0", CultureInfo.CurrentCulture);
        UpdatePreview();
    }

    private void IntroSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading)
            UpdatePreview();
    }

    private void UpdatePreview()
    {
        IntroActivityValueText.Text = IntroActivitySlider.Value.ToString("0.0", CultureInfo.CurrentCulture);
        IntroActivityDescriptionText.Text = LocalizationService.GetActivityDescription(IntroActivitySlider.Value);

        if (!TryGetBodyValues(out var age, out var weight, out var height, out var sex))
        {
            IntroTargetPreviewText.Text = "Enter age, weight and height, and choose female or male to calculate a suggestion.";
            IntroRequirementsText.Text = "You can skip this and enter it later in Profile.";
            return;
        }

        var profile = NutritionProfile.Load(AppServices.Database.GetBodyTargets());
        var targets = NutritionCalculator.Calculate(
            age, sex, weight, height,
            Math.Clamp(IntroActivitySlider.Value, 1, 2),
            GetSelectedTag(IntroWeightTargetComboBox),
            profile.ProteinRatio,
            profile.CarbsRatio,
            profile.FatRatio);

        IntroTargetPreviewText.Text =
            $"{targets.Calories:0} kcal · {targets.Protein:0.#} g protein · {targets.Carbs:0.#} g carbs · {targets.Fat:0.#} g fat";
        IntroRequirementsText.Text = "Mifflin-St Jeor estimate. You can fine-tune these targets later.";
    }

    private void SaveSources()
    {
        AppServices.CiqualSearchEnabled = CiqualSourceToggle.IsOn;
        AppServices.SwissSearchEnabled = SwissSourceToggle.IsOn;
        AppServices.OpenFoodFactsSearchEnabled =
            OpenFoodFactsSourceToggle.IsOn && IntroOffConsentCheckBox.IsChecked == true;
    }

    private void SaveProfile()
    {
        var existing = AppServices.Database.GetBodyTargets();
        var profile = NutritionProfile.Load(existing);
        profile.Age = ToNullableInt(IntroAgeBox.Value);
        profile.Sex = GetSelectedTag(IntroSexComboBox);
        profile.Weight = ToNullableInt(IntroWeightBox.Value);
        profile.Height = ToNullableInt(IntroHeightBox.Value);
        profile.ActivityLevel = Math.Clamp(IntroActivitySlider.Value, 1, 2);
        profile.WeightTarget = GetSelectedTag(IntroWeightTargetComboBox);

        if (TryGetBodyValues(out var age, out var weight, out var height, out var sex))
        {
            var targets = NutritionCalculator.Calculate(
                age, sex, weight, height,
                profile.ActivityLevel,
                profile.WeightTarget,
                profile.ProteinRatio,
                profile.CarbsRatio,
                profile.FatRatio);
            profile.CaloriesTarget = targets.Calories;
            profile.ProteinTarget = targets.Protein;
            profile.CarbsTarget = targets.Carbs;
            profile.FatTarget = targets.Fat;
        }

        AppServices.Database.SetBodyTargets(profile.ToJson(existing));
        AppServices.NotifyDataChanged();
    }

    private bool TryGetBodyValues(out int age, out int weight, out int height, out string sex)
    {
        age = ToNullableInt(IntroAgeBox.Value) ?? 0;
        weight = ToNullableInt(IntroWeightBox.Value) ?? 0;
        height = ToNullableInt(IntroHeightBox.Value) ?? 0;
        sex = GetSelectedTag(IntroSexComboBox);
        return age > 0 && weight > 0 && height > 0 && sex is "female" or "male";
    }

    private static void ConfigureNumber(NumberBox box, double minimum, double maximum, double step)
    {
        box.Minimum = minimum;
        box.Maximum = maximum;
        box.SmallChange = step;
    }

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
