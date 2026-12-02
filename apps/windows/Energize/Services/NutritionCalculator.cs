namespace Energize.Services;

public sealed record CalculatedTargets(double Calories, double Protein, double Carbs, double Fat);

public static class NutritionCalculator
{
    public static double GetWeightTargetFactor(string weightTarget)
    {
        return weightTarget switch
        {
            "strong_loss" => 0.80,
            "moderate_loss" => 0.85,
            "slight_loss" => 0.90,
            "slight_gain" => 1.10,
            "moderate_gain" => 1.15,
            "strong_gain" => 1.20,
            _ => 1.00
        };
    }

    public static CalculatedTargets Calculate(
        int age,
        string sex,
        int weight,
        int height,
        double activityLevel,
        string weightTarget,
        double proteinRatio = 20,
        double carbsRatio = 50,
        double fatRatio = 30)
    {
        var sexFactor = sex == "female" ? -161 : 5;
        var bmr = 10 * weight + 6.25 * height - 5 * age + sexFactor;
        var calories = Math.Round(bmr * activityLevel * GetWeightTargetFactor(weightTarget), 0);

        return new CalculatedTargets(
            calories,
            Math.Round(calories * Math.Max(0, proteinRatio) / 100 / 4, 1),
            Math.Round(calories * Math.Max(0, carbsRatio) / 100 / 4, 1),
            Math.Round(calories * Math.Max(0, fatRatio) / 100 / 9, 1));
    }
}
