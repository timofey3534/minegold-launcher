using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace MineGold.Avalonia;

/// <summary>Минимальная замена MessageBox (в Avalonia из коробки её нет).</summary>
public static class Dialogs
{
    public static async Task ShowAsync(Window owner, string title, string message)
    {
        var text = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 420,
            Foreground = new SolidColorBrush(Color.Parse("#D8DCF0")),
            FontSize = 12,
        };
        var ok = new Button
        {
            Content = "OK",
            Classes = { "gold" },
            HorizontalAlignment = HorizontalAlignment.Center,
            MinWidth = 100,
        };
        var panel = new StackPanel { Spacing = 16, Margin = new Thickness(24, 20) };
        panel.Children.Add(text);
        panel.Children.Add(ok);

        var w = new Window
        {
            Title = title,
            Width = 480,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            SystemDecorations = SystemDecorations.None,
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
            Background = Brushes.Transparent,
            Content = new Border
            {
                Background = new SolidColorBrush(Color.Parse("#14151E")),
                BorderBrush = new SolidColorBrush(Color.Parse("#2A2E45")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Child = panel,
            },
        };
        ok.Click += (_, _) => w.Close();
        await w.ShowDialog(owner);
    }
}
