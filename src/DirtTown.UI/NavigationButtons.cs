using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DirtTown.UI;
public static class NavigationButtons
{
    public static void Configure(Button button, string label, string glyph)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var icon = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14, Width = 22, VerticalAlignment = VerticalAlignment.Center };
        icon.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        text.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = button });
        icon.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = button, Converter = new IconBrushConverter() });
        row.Children.Add(icon); row.Children.Add(text); button.Content = row;
        button.HorizontalContentAlignment = HorizontalAlignment.Left;
        button.Padding = new Thickness(10,8,8,8); button.MinHeight = 34;
        if(button.ToolTip == null) button.ToolTip = label;
    }
    private sealed class IconBrushConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, System.Type targetType, object parameter, System.Globalization.CultureInfo culture) => value is SolidColorBrush b && b.Color.R < 80 ? value : new SolidColorBrush(Color.FromRgb(233,183,71));
        public object ConvertBack(object value, System.Type targetType, object parameter, System.Globalization.CultureInfo culture) => throw new System.NotSupportedException();
    }
}
