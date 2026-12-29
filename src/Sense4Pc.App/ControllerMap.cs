using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using static Sense4Pc.App.PageStyle;

namespace Sense4Pc.App;

[Flags]
internal enum Part { None = 0, L2 = 1, R2 = 2, LeftGrip = 4, RightGrip = 8 }

internal sealed class ControllerMap : Canvas
{
    private readonly Dictionary<Part, ToggleButton> _buttons = [];

    public ControllerMap(Action<Part> pick)
    {
        Width = 300;
        Height = 190;
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Top;
        Children.Add(new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M 65,43 C 83,30 106,32 120,39 L 180,39 C 194,32 217,30 235,43 C 257,58 279,122 280,159 C 281,188 251,192 238,171 C 225,150 218,139 202,139 L 98,139 C 82,139 75,150 62,171 C 49,192 19,188 20,159 C 21,122 43,58 65,43 Z"),
            Fill = Surface, Stroke = Muted, StrokeThickness = 1,
        });
        Place(new Border { Width = 68, Height = 39, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), BorderBrush = Line }, 116, 48);
        foreach (var x in new[] { 101, 168 })
            Place(new Border { Width = 31, Height = 31, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), BorderBrush = Line }, x, 96);
        Add(Part.L2, "L2", 57, 0, 60, 34);
        Add(Part.R2, "R2", 183, 0, 60, 34);
        Add(Part.LeftGrip, "Left grip", 25, 108, 74, 45);
        Add(Part.RightGrip, "Right grip", 201, 108, 74, 45);

        void Add(Part part, string label, int x, int y, int width, int height)
        {
            var face = new Border
            {
                CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(2),
                Child = Text(label, 13, bold: true),
            };
            ((TextBlock)face.Child).TextAlignment = TextAlignment.Center;
            var button = new ToggleButton
            {
                Content = face, Width = width, Height = height,
                CornerRadius = new CornerRadius(12), Padding = new Thickness(0), BorderThickness = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
            };
            button.Click += (_, _) => pick(part);
            _buttons.Add(part, button);
            Place(button, x, y);
        }
    }

    private void Place(Control control, int x, int y)
    {
        SetLeft(control, x);
        SetTop(control, y);
        Children.Add(control);
    }

    public void Highlight(Part selected, Part filter, Part active)
    {
        foreach (var (part, button) in _buttons)
        {
            button.IsChecked = (selected & part) != 0;
            var lit = (active & part) != 0;
            var face = (Border)button.Content!;
            face.Background = lit ? Activity : button.IsChecked == true ? Accent : Line;
            face.BorderBrush = filter == part ? Brushes.White : Brushes.Transparent;
            ((TextBlock)face.Child!).Foreground = lit || button.IsChecked == true ? PageStyle.Background : Brushes.White;
        }
    }
}
