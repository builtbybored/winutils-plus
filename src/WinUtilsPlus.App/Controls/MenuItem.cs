using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace WinUtilsPlus.App.Controls;

/// <summary>One entry in the side menu. Its look is in Styles/Controls.xaml.</summary>
public sealed partial class MenuItem : ListViewItem
{
    public static readonly DependencyProperty IconDataProperty = DependencyProperty.Register(
        nameof(IconData), typeof(Geometry), typeof(MenuItem), new PropertyMetadata(null));

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(MenuItem), new PropertyMetadata("", OnLabelChanged));

    public Geometry? IconData
    {
        get => (Geometry?)GetValue(IconDataProperty);
        set => SetValue(IconDataProperty, value);
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    private static void OnLabelChanged(DependencyObject item, DependencyPropertyChangedEventArgs args)
    {
        AutomationProperties.SetName(item, (string)args.NewValue);
    }
}
