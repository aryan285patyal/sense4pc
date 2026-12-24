using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static Sense4Pc.App.Prototype.Ui;

namespace Sense4Pc.App.Prototype;

/// <summary>PROTOTYPE. Pieces used on more than one page.</summary>
internal static class Shared
{
    public static ComboBox Pick<T>(IEnumerable<T> options, T? selected, Func<T, string> show, Action<T> picked, string hint = "") where T : class
    {
        var items = options.ToList();
        var box = new ComboBox { ItemsSource = items.Select(show).ToList(), SelectedIndex = selected is null ? -1 : items.IndexOf(selected), PlaceholderText = hint, HorizontalAlignment = HorizontalAlignment.Stretch };
        box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0 && items[box.SelectedIndex] != selected) picked(items[box.SelectedIndex]); };
        return box;
    }

    public static Control Status(Session s) => Row(8,
        Dot(s.Connected ? Good : s.State == FakeState.Loading ? Dim : Bad),
        Text(s.Connected ? "Controller connected" : s.State == FakeState.Loading ? s.ControllerStatus : "No controller", 13, Dim));

    public static StackPanel Notices(Session s)
    {
        var notices = Column(1);
        foreach (var error in new[] { s.SaveError, s.Problem }.OfType<string>())
            notices.Children.Add(new Border { Background = BadBack, Padding = new Thickness(24, 9), Child = Text(error, 13, Bad) });
        if (s.Message is { } message)
            notices.Children.Add(new Border { Background = Surface, Padding = new Thickness(24, 9), Child = Text(message, 13) });
        return notices;
    }

    public static Control Loading(string text) => Column(14, Text(text, 16, Dim), Busy()).Pad(0, 40);

    /// <summary>One set for every game.</summary>
    public static Button SettingsButton(Session s)
    {
        var rows = Column(10, Text("Controller settings, for every game", 15, weight: FontWeight.SemiBold));
        void Strength(string label, double value, Action<double> set)
        {
            var text = Text($"{value:0}%", 13);
            var slider = new Slider { Maximum = 100, Value = value };
            slider.ValueChanged += (_, a) => { set(a.NewValue); text.Text = $"{a.NewValue:0}%"; };
            rows.Children.Add(Grid_("120,*,46", "Auto", Text(label, 13, Dim).At(0), slider.Pad(0, -6, 12, -6).At(1), text.At(2)));
        }
        Strength("Haptic strength", s.HapticStrength, v => s.HapticStrength = v);
        Strength("Trigger strength", s.TriggerStrength, v => s.TriggerStrength = v);
        var exclusive = new CheckBox { IsChecked = s.ExclusiveHaptics, Content = Text("Exclusive haptics (mutes the controller's speaker and headset jack)", 13) };
        exclusive.IsCheckedChanged += (_, _) => s.ExclusiveHaptics = exclusive.IsChecked == true;
        rows.Children.Add(exclusive);
        var button = Button("Controller settings", () => { });
        button.Flyout = new Flyout { Content = new Border { Width = 380, Padding = new Thickness(10), Child = rows } };
        return button;
    }

    public static Control Dialog(Question q)
    {
        var answers = Row(8);
        answers.HorizontalAlignment = HorizontalAlignment.Right;
        foreach (var (label, primary, act) in q.Answers.Reverse())
            answers.Children.Add(Button(label, act, primary));
        return new Border
        {
            Background = Brush.Parse("#B0000000"),
            Child = new Border
            {
                Background = Surface, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(24, 20), Width = 460,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = Column(20, Text(q.Text, 15), answers),
            },
        };
    }
}
