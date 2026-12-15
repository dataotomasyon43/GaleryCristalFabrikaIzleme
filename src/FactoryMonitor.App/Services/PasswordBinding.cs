using System.Windows;
using System.Windows.Controls;

namespace FactoryMonitor.App.Services;

/// <summary>PasswordBox doğrudan bağlama desteklemez; bu ek özellik iki yönlü bağlar.</summary>
public static class PasswordBinding
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.RegisterAttached("Value", typeof(string), typeof(PasswordBinding),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

    public static string? GetValue(DependencyObject d) => (string?)d.GetValue(ValueProperty);
    public static void SetValue(DependencyObject d, string? value) => d.SetValue(ValueProperty, value);

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordBox box) return;
        box.PasswordChanged -= OnPasswordChanged;
        if (box.Password != (string?)e.NewValue) box.Password = (string?)e.NewValue ?? "";
        box.PasswordChanged += OnPasswordChanged;
    }

    private static void OnPasswordChanged(object sender, RoutedEventArgs e) => SetValue((PasswordBox)sender, ((PasswordBox)sender).Password);
}
