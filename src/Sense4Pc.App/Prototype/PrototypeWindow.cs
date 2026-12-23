using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using static Sense4Pc.App.Prototype.Ui;

namespace Sense4Pc.App.Prototype;

/// <summary>PROTOTYPE host: three main-screen layouts over fake data. See README.md in this folder.</summary>
internal sealed class PrototypeApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new PrototypeWindow(Option(desktop.Args, "--variant") ?? "A", Enum.TryParse<FakeState>(Option(desktop.Args, "--state"), true, out var state) ? state : FakeState.Ready);
            window.Closed += (_, _) => desktop.Shutdown();
            window.Show();
        }
        base.OnFrameworkInitializationCompleted();
    }

    private static string? Option(string[]? args, string name) => args?.SkipWhile(a => a != name).Skip(1).FirstOrDefault();
}

internal sealed class PrototypeWindow : Window
{
    private static readonly (string Key, string Name, Func<Session, Control> Build)[] Variants =
        [("A", VariantA.Name, VariantA.Build), ("B", VariantB.Name, VariantB.Build), ("C", VariantC.Name, VariantC.Build)];

    private int _variant;
    private FakeState _state;
    private Session _session = null!;

    public PrototypeWindow(string variant, FakeState state)
    {
        (Width, Height, MinWidth, MinHeight, Background) = (1120, 740, 980, 640, Back);
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        Show(Math.Max(0, Array.FindIndex(Variants, v => v.Key.Equals(variant, StringComparison.OrdinalIgnoreCase))), state);
    }

    /// <summary>Switches layout or state. Edits survive a layout switch and are dropped by a state switch.</summary>
    public void Show(int variant, FakeState state)
    {
        var states = Enum.GetValues<FakeState>().Length;
        _variant = (variant + Variants.Length) % Variants.Length;
        _state = (FakeState)(((int)state + states) % states);
        if (_session?.State != _state)
            _session = new Session(_state) { Refresh = () => Dispatcher.UIThread.Post(Build) };
        Build();
    }

    private void Build()
    {
        var (key, name, build) = Variants[_variant];
        Title = $"PROTOTYPE {key} ({name}), {_state}";
        _session.Touched = null;
        var layers = new Panel();
        layers.Children.Add(build(_session));
        layers.Children.Add(Switcher(key, name));
        Content = layers;
    }

    private Border Switcher(string key, string name)
    {
        TextBlock Label(string text, double width) => new() { Text = text, Width = width, Foreground = Brushes.Black, FontWeight = FontWeight.SemiBold, FontSize = 13, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Button Arrow(string glyph, Action click)
        {
            var button = Button(glyph, click);
            (button.Background, button.Padding) = (Brushes.Transparent, new Thickness(10, 4));
            ((TextBlock)button.Content!).Foreground = Brushes.Black;
            return button;
        }
        return new Border
        {
            Background = Brush.Parse("#FFD84D"), CornerRadius = new CornerRadius(20), Padding = new Thickness(6, 4), Margin = new Thickness(0, 0, 0, 12),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
            Child = Row(2, Arrow("←", () => Show(_variant - 1, _state)), Label($"{key} ({name})", 160), Arrow("→", () => Show(_variant + 1, _state)),
                Label("state", 44), Arrow("↑", () => Show(_variant, _state - 1)), Label(_state.ToString(), 130), Arrow("↓", () => Show(_variant, _state + 1))),
        };
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        (int Variant, int State)? step = e.Key switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, -1), Key.Down => (0, 1), _ => null };
        if (step is not { } s || FocusManager?.GetFocusedElement() is TextBox or ComboBox or Slider)
            return;
        e.Handled = true;
        Show(_variant + s.Variant, _state + s.State);
    }
}
