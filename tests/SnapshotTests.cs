using System.Windows;
using System.Windows.Controls;

namespace DualSenseUtility.Tests;

[TestClass, DoNotParallelize]
public class SnapshotTests
{
    [STATestMethod, DataRow(false), DataRow(true)]
    public void Controls_use_the_fluent_theme(bool dark)
    {
        var panel = new StackPanel { Margin = new(24) };
        foreach (var style in new[] { "CaptionTextBlockStyle", "BodyTextBlockStyle", "BodyStrongTextBlockStyle", "SubtitleTextBlockStyle", "TitleTextBlockStyle" })
        {
            var text = new TextBlock { Text = style };
            text.SetResourceReference(FrameworkElement.StyleProperty, style);
            panel.Children.Add(text);
        }
        var secondary = new TextBlock { Text = "TextFillColorSecondaryBrush" };
        secondary.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        panel.Children.Add(secondary);
        panel.Children.Add(new Slider { Value = 4 });
        panel.Children.Add(new RadioButton { Content = "RadioButton", IsChecked = true });
        panel.Children.Add(new Button { Content = "Button" });
        panel.Children.Add(new ComboBox { ItemsSource = new[] { "ComboBox" }, SelectedIndex = 0 });
        Snapshot.Save(panel, $"theme-{(dark ? "dark" : "light")}", 420, 420, dark);
    }
}
