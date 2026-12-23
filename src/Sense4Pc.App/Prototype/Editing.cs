using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using static Sense4Pc.App.Prototype.Ui;

namespace Sense4Pc.App.Prototype;

/// <summary>PROTOTYPE. The controls that edit one thing. Where they sit is up to each layout.</summary>
internal static class Editing
{
    /// <summary>Sliders for every value of an Effect, limited to what the controller can do.</summary>
    public static Control Sliders(Session s, FakeEffect e, EffectCurve curve)
    {
        var rows = Column(6);
        void Changed() { curve.InvalidateVisual(); s.Touch(); }
        Slider Add(string label, double min, double max, double value, Func<double, string> show, Action<double> set)
        {
            var text = Text(show(value), 13);
            var slider = new Slider { Minimum = min, Maximum = max, Value = value, IsEnabled = !s.ReadOnly, TickFrequency = 1, IsSnapToTickEnabled = true, MinWidth = 120 };
            slider.ValueChanged += (_, args) => { set(args.NewValue); text.Text = show(args.NewValue); Changed(); };
            rows.Children.Add(Grid_("110,*,70", "Auto", Text(label, 13, Dim).At(0), slider.Pad(0, -6, 12, -6).At(1), text.At(2)));
            return slider;
        }

        if (e.IsHaptic)
        {
            Add("Strength", 0, 100, e.Amplitude * 100, v => $"{v:0}%", v => e.Amplitude = v / 100);
            Add("Frequency", 20, 400, e.Hertz, v => $"{v:0} Hz", v => e.Hertz = v);
            Slider? attack = null, release = null;
            Add("Length", 10, 1000, e.DurationMs, v => $"{v:0} ms", v => { e.DurationMs = v; attack!.Maximum = release!.Maximum = v; });
            attack = Add("Fade in", 0, e.DurationMs, e.AttackMs, v => $"{v:0} ms", v => e.AttackMs = v);
            release = Add("Fade out", 0, e.DurationMs, e.ReleaseMs, v => $"{v:0} ms", v => e.ReleaseMs = v);
        }
        else
        {
            var click = e.Kind == Kind.WeaponClick;
            Add("Strength", 1, 8, e.Strength, v => $"{v:0} of 8", v => e.Strength = (int)v);
            Slider? end = null;
            Add("Starts at", click ? 2 : 0, click ? 7 : 9, e.Start, v => $"zone {v:0}", v => { e.Start = (int)v; if (end is not null) end.Minimum = v + 1; });
            if (click) end = Add("Gives way at", e.Start + 1, 8, e.End, v => $"zone {v:0}", v => e.End = (int)v);
        }
        return rows;
    }

    public static Control Name(Session s, FakeEffect e, double size)
    {
        var box = new TextBox { Text = e.Name, FontSize = size, IsReadOnly = s.ReadOnly, BorderThickness = new Thickness(0, 0, 0, 1), Background = Brushes.Transparent, Padding = new Thickness(0, 4), MinWidth = 200 };
        box.TextChanged += (_, _) => { if (box.Text is { } name && name != e.Name) { e.Name = name; s.Touch(); } };
        return box;
    }

    public static Button FeelIt(Session s, FakeEffect e, bool primary = false) =>
        Button("Feel it", () => { s.Message = $"Prototype: \"{e.Name}\" would play on the controller now."; s.Refresh(); }, primary, s.Connected && !(e.IsHaptic && s.State == FakeState.HapticsUnavailable));

    public static ComboBox Pick<T>(IEnumerable<T> options, T? selected, Func<T, string> show, Action<T> picked, bool enabled, string hint = "") where T : class
    {
        var items = options.ToList();
        var box = new ComboBox { ItemsSource = items.Select(show).ToList(), SelectedIndex = selected is null ? -1 : items.IndexOf(selected), PlaceholderText = hint, IsEnabled = enabled, MinWidth = 180, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0 && items[box.SelectedIndex] != selected) picked(items[box.SelectedIndex]); };
        return box;
    }

    public static Control SaveBar(Session s)
    {
        if (s.ReadOnly)
            return Row(12, Text("Built-in Profile, read-only", 13, Dim), Button("Customize", s.Customize, primary: true));
        var bar = Row(8);
        void Fill()
        {
            bar.Children.Clear();
            bar.Children.Add(Text(s.Dirty ? "Unsaved changes" : "All changes saved", 13, Dim).Pad(0, 0, 6));
            bar.Children.Add(Button("Revert", s.Revert, enabled: s.Dirty));
            bar.Children.Add(Button("Save", s.Save, primary: true, enabled: s.Dirty));
        }
        Fill();
        s.Touched = Fill;
        return bar;
    }

    public static Control Settings(Session s, Part? only = null)
    {
        var rows = Column(8);
        void Strength(string label, double value, Action<double> set)
        {
            var text = Text($"{value:0}%", 13);
            var slider = new Slider { Maximum = 100, Value = value, MinWidth = 140 };
            slider.ValueChanged += (_, a) => { set(a.NewValue); text.Text = $"{a.NewValue:0}%"; };
            rows.Children.Add(Grid_("130,*,50", "Auto", Text(label, 13, Dim).At(0), slider.Pad(0, -6, 12, -6).At(1), text.At(2)));
        }
        if (only is null or Part.Grips)
        {
            Strength("Haptic strength", s.HapticStrength, v => s.HapticStrength = v);
            var exclusive = new CheckBox { IsChecked = s.ExclusiveHaptics, Content = Text("Exclusive haptics (mutes the controller's speaker and headset jack)", 13) };
            exclusive.IsCheckedChanged += (_, _) => s.ExclusiveHaptics = exclusive.IsChecked == true;
            rows.Children.Add(exclusive);
        }
        if (only is null or Part.R2 or Part.L2)
            Strength("Trigger strength", s.TriggerStrength, v => s.TriggerStrength = v);
        return rows;
    }

    public static Control Status(Session s) => Row(8,
        Dot(s.Connected ? Good : s.State == FakeState.Loading ? Dim : Bad), Text(s.Connected ? "Controller connected" : s.State == FakeState.Loading ? s.ControllerStatus : "No controller", 13, Dim),
        Dot(s.Live.StartsWith("Game") ? Good : s.State == FakeState.PortInUse ? Bad : Dim).Pad(10), Text(s.Live, 13, Dim));

    /// <summary>Problems and results, in the order the user should deal with them.</summary>
    public static StackPanel Notices(Session s)
    {
        var notices = Column(1);
        foreach (var error in new[] { s.SaveError, s.Problem }.OfType<string>())
            notices.Children.Add(new Border { Background = BadBack, Padding = new Thickness(24, 9), Child = Text(error, 13, Bad) });
        if (s.Message is { } message)
            notices.Children.Add(new Border { Background = Surface, Padding = new Thickness(24, 9), Child = Text(message, 13) });
        return notices;
    }

    public static Control Loading(string text) => Column(14, Text(text, 16, Dim), Busy()).Pad(32, 40, 32);
}

/// <summary>Draws the Effect: a haptic's waveform over time, or a trigger's resistance over its travel.</summary>
internal sealed class EffectCurve(FakeEffect effect) : Control
{
    public override void Render(DrawingContext g)
    {
        var (w, h) = (Bounds.Width, Bounds.Height);
        g.FillRectangle(Surface, new Rect(0, 0, w, h), 6);
        var pen = new Pen(Accent, 2);
        if (effect.IsHaptic)
        {
            g.DrawLine(new Pen(Line), new Point(0, h / 2), new Point(w, h / 2));
            Point? last = null;
            var steps = (int)Math.Max(2, w * 2);
            for (var i = 0; i <= steps; i++)
            {
                var ms = effect.DurationMs * i / steps;
                var envelope = Math.Min(1, Math.Min(effect.AttackMs > 0 ? ms / effect.AttackMs : 1, effect.ReleaseMs > 0 ? (effect.DurationMs - ms) / effect.ReleaseMs : 1));
                var next = new Point(w * i / steps, h / 2 - h * .44 * effect.Amplitude * envelope * Math.Sin(2 * Math.PI * effect.Hertz * ms / 1000));
                if (last is { } from) g.DrawLine(pen, from, next);
                last = next;
            }
            return;
        }
        for (var zone = 0; zone < 10; zone++)
        {
            var on = zone >= effect.Start && (effect.Kind == Kind.Resistance || zone < effect.End);
            var bar = on ? h * .82 * effect.Strength / 8 : 3;
            g.FillRectangle(on ? Accent : Line, new Rect(w * zone / 10 + 3, h - bar - 4, w / 10 - 6, bar), 3);
        }
    }
}
