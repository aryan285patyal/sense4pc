using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Sense4Pc.App.Prototype;

/// <summary>PROTOTYPE. Palette and tiny control helpers; layouts are deliberately not shared.</summary>
internal static class Ui
{
    public static readonly IBrush Back = Brush.Parse("#12151A"), Surface = Brush.Parse("#1A1F26"), Line = Brush.Parse("#303843"),
        Ink = Brush.Parse("#EEF1F5"), Dim = Brush.Parse("#A3ADBA"), Accent = Brush.Parse("#7AA7FF"),
        Good = Brush.Parse("#58C792"), Bad = Brush.Parse("#FF8A80"), BadBack = Brush.Parse("#3A2022");

    public static TextBlock Text(string text, double size = 14, IBrush? color = null, FontWeight weight = FontWeight.Normal) =>
        new() { Text = text, FontSize = size, Foreground = color ?? Ink, FontWeight = weight, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };

    public static TextBlock Mono(string text, double size = 13, IBrush? color = null)
    {
        var block = Text(text, size, color);
        block.FontFamily = new FontFamily("Noto Sans Mono, monospace");
        return block;
    }

    public static Ellipse Dot(IBrush color, double size = 10) => new() { Width = size, Height = size, Fill = color, VerticalAlignment = VerticalAlignment.Center };

    public static StackPanel Row(double spacing, params Control[] children) => Stack(Orientation.Horizontal, spacing, children);

    public static StackPanel Column(double spacing, params Control[] children) => Stack(Orientation.Vertical, spacing, children);

    private static StackPanel Stack(Orientation orientation, double spacing, Control[] children)
    {
        var panel = new StackPanel { Orientation = orientation, Spacing = spacing };
        panel.Children.AddRange(children);
        return panel;
    }

    public static Button Button(string label, Action click, bool primary = false, bool enabled = true)
    {
        primary &= enabled;
        var button = new Button
        {
            Content = new TextBlock { Text = label, Foreground = primary ? Back : Ink, FontWeight = primary ? FontWeight.SemiBold : FontWeight.Normal }, Focusable = false, IsEnabled = enabled,
            Opacity = enabled ? 1 : .45, Padding = new Thickness(12, 7), Background = primary ? Accent : Line,
        };
        button.Click += (_, _) => click();
        return button;
    }

    public static T Pad<T>(this T control, double left, double top = 0, double right = 0, double bottom = 0) where T : Control
    {
        control.Margin = new Thickness(left, top, right, bottom);
        return control;
    }

    public static T At<T>(this T control, int column = 0, int row = 0) where T : Control
    {
        Grid.SetColumn(control, column);
        Grid.SetRow(control, row);
        return control;
    }

    public static Grid Grid_(string columns, string rows, params Control[] children)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(columns), RowDefinitions = new RowDefinitions(rows) };
        grid.Children.AddRange(children);
        return grid;
    }

    public static ProgressBar Busy() => new() { IsIndeterminate = true, Foreground = Accent, Height = 3, MinWidth = 120, VerticalAlignment = VerticalAlignment.Center };
}
