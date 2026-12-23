using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static Sense4Pc.App.Prototype.Editing;
using static Sense4Pc.App.Prototype.Ui;

namespace Sense4Pc.App.Prototype;

/// <summary>PROTOTYPE C, Effect studio: a library of Effects, a large editor, and what plays each one.</summary>
internal static class VariantC
{
    public const string Name = "Effect studio";

    public static Control Build(Session s)
    {
        var library = Column(2, Text(s.Game, 20, weight: FontWeight.SemiBold).Pad(12, 0, 0, 4));
        if (s.State != FakeState.Loading)
        {
            Group(library, s, "Haptics", Kind.Haptic, s.Effects.Where(e => e.IsHaptic));
            Group(library, s, "Trigger feels", Kind.WeaponClick, s.Effects.Where(e => !e.IsHaptic));
        }
        var settings = Button("Controller settings", () => { });
        settings.Flyout = new Flyout { Content = new Border { Width = 380, Padding = new Thickness(10), Child = Settings(s) } };
        var side = new Border
        {
            Background = Surface, Padding = new Thickness(8, 20, 8, 16),
            Child = Grid_("*", "*,Auto", new ScrollViewer { Content = library }.At(0, 0), settings.Pad(12, 10).At(0, 1)),
        };

        Control stage = s.State == FakeState.Loading ? Loading("Loading your Profile…") : s.Effect is { } e ? Studio(s, e) : Empty(s);
        var foot = new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(28, 10), Child = Grid_("*,Auto", "Auto", Status(s).At(0), SaveBar(s).At(1)) };
        var main = Grid_("*", "Auto,*,Auto", Notices(s).At(0, 0), stage.At(0, 1), foot.At(0, 2));
        main.Pad(0, 0, 0, 56);
        return Grid_("230,*", "*", side.At(0), main.At(1));
    }

    private static void Group(StackPanel library, Session s, string title, Kind kind, IEnumerable<FakeEffect> effects)
    {
        library.Children.Add(Text(title, 13, Dim).Pad(12, 16, 0, 4));
        foreach (var e in effects)
        {
            var uses = s.Links.Count(l => l.Effect == e);
            var item = new Button
            {
                Focusable = false, HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(12, 8), Background = s.Effect == e ? Line : Brushes.Transparent,
                Content = Column(1, Text(e.Name, 14), Text(uses == 0 ? "Not linked" : string.Join(", ", s.Links.Where(l => l.Effect == e).Select(l => l.Source.Name)), 12, Dim)),
            };
            item.Click += (_, _) => { s.Effect = e; s.Message = null; s.Refresh(); };
            library.Children.Add(item);
        }
        library.Children.Add(Button(kind == Kind.Haptic ? "+ New haptic" : "+ New trigger feel", () => s.Change(() => s.NewEffect(kind)), enabled: !s.ReadOnly).Pad(12, 6));
    }

    private static Control Empty(Session s) => Column(14, Text("Make your first feel", 28, weight: FontWeight.SemiBold),
        Text("Start with a haptic for something that happens, like a shot. Shape it here with the controller in your hands, then choose what plays it.", 15, Dim),
        Row(8, Button("New haptic", () => s.Change(() => s.NewEffect(Kind.Haptic)), primary: true), Button("New trigger feel", () => s.Change(() => s.NewEffect(Kind.WeaponClick))))).Pad(32, 40, 60);

    private static Grid Studio(Session s, FakeEffect e)
    {
        var curve = new EffectCurve(e) { MinHeight = 120 };
        var actions = Row(8, FeelIt(s, e, primary: true),
            Button("Duplicate", () => s.Change(() => { var copy = e.Copy(e.Name + " copy"); s.Effects.Add(copy); s.Effect = copy; }), enabled: !s.ReadOnly),
            Button("Delete", () => s.Change(() => s.Delete(e)), enabled: !s.ReadOnly));

        var plays = Column(8, Text("Plays when", 15, weight: FontWeight.SemiBold));
        foreach (var link in s.Links.Where(l => l.Effect == e).ToList())
            plays.Children.Add(Grid_("*,Auto", "Auto", Text(link.Source.ToString(), 14).At(0), Button("Unlink", () => s.Change(() => s.Links.Remove(link)), enabled: !s.ReadOnly).At(1)));
        plays.Children.Add(Pick(s.SourcesFor(e).Where(x => s.Links.All(l => l.Effect != e || l.Source != x)), null, x => x.ToString(),
            x => s.Change(() => s.Links.Add(new FakeLink { Source = x, Effect = e })), !s.ReadOnly, "Link to…"));

        var options = Column(8);
        if (!e.IsHaptic)
            options.Children.Add(Row(8,
                Button("R2", () => s.Change(() => e.Trigger = Part.R2), e.Trigger == Part.R2, !s.ReadOnly), Button("L2", () => s.Change(() => e.Trigger = Part.L2), e.Trigger == Part.L2, !s.ReadOnly),
                Button("Gun click", () => s.Change(() => { e.Kind = Kind.WeaponClick; e.Start = Math.Clamp(e.Start, 2, 7); e.End = Math.Clamp(e.End, e.Start + 1, 8); }), e.Kind == Kind.WeaponClick, !s.ReadOnly).Pad(16),
                Button("Resistance", () => s.Change(() => e.Kind = Kind.Resistance), e.Kind == Kind.Resistance, !s.ReadOnly)));
        options.Children.Add(Sliders(s, e, curve));

        var head = Grid_("*,Auto", "Auto", Editing.Name(s, e, 24).At(0), actions.Pad(20).At(1));
        var axis = Grid_("*,Auto", "Auto", Text(e.IsHaptic ? "Start" : "Released", 12, Dim).At(0), Text(e.IsHaptic ? "End" : "Fully pulled", 12, Dim).At(1));
        var bottom = Grid_("*,270", "Auto", options.At(0), plays.Pad(32).At(1));
        return Grid_("*", "Auto,*,Auto,Auto", head.At(0, 0), curve.Pad(0, 18, 0, 6).At(0, 1), axis.At(0, 2), bottom.Pad(0, 18).At(0, 3)).Pad(28, 20, 28, 18);
    }
}
