using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Sense4Pc.App;

internal static class PageStyle
{
    public static readonly IBrush Background = Brush.Parse("#12151A");
    public static readonly IBrush Surface = Brush.Parse("#1A1F26");
    public static readonly IBrush Line = Brush.Parse("#303843");
    public static readonly IBrush Muted = Brush.Parse("#ADB8C7");
    public static readonly IBrush Accent = Brush.Parse("#86AFFF");
    public static readonly IBrush Activity = Brush.Parse("#FFC857");
    public static readonly IBrush Error = Brush.Parse("#FF9C93");

    public static TextBlock Text(string text, double size = 14, IBrush? color = null, bool bold = false) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = color ?? Brushes.White,
        FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static Button Button(string label, Action click)
    {
        var button = new Button { Content = Text(label), Background = Line, Padding = new Thickness(12, 8) };
        button.Click += (_, _) => click();
        return button;
    }

    public static StackPanel Row(params Control[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        row.Children.AddRange(controls);
        return row;
    }
}
