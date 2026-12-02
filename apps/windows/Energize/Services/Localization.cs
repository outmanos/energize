using System.Reflection;
using Microsoft.UI.Xaml;

namespace Energize.Services;

public static class Localization
{
    public static readonly DependencyProperty KeyProperty = DependencyProperty.RegisterAttached(
        "Key", typeof(string), typeof(Localization), new PropertyMetadata(null, OnKeyChanged));

    public static readonly DependencyProperty Key2Property = DependencyProperty.RegisterAttached(
        "Key2", typeof(string), typeof(Localization), new PropertyMetadata(null, OnKeyChanged));

    public static readonly DependencyProperty Key3Property = DependencyProperty.RegisterAttached(
        "Key3", typeof(string), typeof(Localization), new PropertyMetadata(null, OnKeyChanged));

    public static void SetKey(DependencyObject element, string value) => element.SetValue(KeyProperty, value);
    public static string? GetKey(DependencyObject element) => (string?)element.GetValue(KeyProperty);

    public static void SetKey2(DependencyObject element, string value) => element.SetValue(Key2Property, value);
    public static string? GetKey2(DependencyObject element) => (string?)element.GetValue(Key2Property);

    public static void SetKey3(DependencyObject element, string value) => element.SetValue(Key3Property, value);
    public static string? GetKey3(DependencyObject element) => (string?)element.GetValue(Key3Property);

    private static void OnKeyChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        Apply(element, args.NewValue as string);
    }

    private static void Apply(DependencyObject element, string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;

        var split = key.LastIndexOf('.');
        if (split <= 0 || split == key.Length - 1)
            return;

        var propertyName = key[(split + 1)..];
        var value = LocalizationService.Get(key);
        if (value == key)
            return;

        if (string.Equals(propertyName, "AutomationProperties.Name", StringComparison.Ordinal))
        {
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(element, value);
            return;
        }

        var property = element.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        if (property?.CanWrite != true)
            return;

        if (property.PropertyType == typeof(string) || property.PropertyType == typeof(object))
        {
            property.SetValue(element, value);
            return;
        }

        try
        {
            property.SetValue(element, Convert.ChangeType(value, property.PropertyType));
        }
        catch
        {
        }
    }
}