using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static Sense4Pc.App.Prototype.Editing;
using static Sense4Pc.App.Prototype.Ui;

namespace Sense4Pc.App.Prototype;

/// <summary>PROTOTYPE A, Rules: one page of "when this happens, feel that", edited in place.</summary>
internal static class VariantA
{
    public const string Name = "Rules";

    public static Control Build(Session s)
    {
        var page = Column(0);
        page.Width = 780;
        page.Pad(0, 28, 0, 90);
        page.Children.Add(Grid_("*,Auto", "Auto", Column(8, Text($"How {s.Game} feels", 30, weight: FontWeight.SemiBold), Status(s)).At(0), SaveBar(s).At(1)));

        if (s.State == FakeState.Loading)
            page.Children.Add(Loading("Loading your Profile…").Pad(0, 40));
        else
        {
            Section(page, s, "When the game reports", s.Links.Where(l => !l.Source.IsInput), input: false);
            Section(page, s, "When you use the controller", s.Links.Where(l => l.Source.IsInput), input: true);
        }
        page.Children.Add(Text("Controller settings", 17, weight: FontWeight.SemiBold).Pad(0, 34, 0, 10));
        page.Children.Add(Settings(s));

        return Grid_("*", "Auto,*", Notices(s).At(0, 0), new ScrollViewer { Content = page }.At(0, 1));
    }

    private static void Section(StackPanel page, Session s, string title, IEnumerable<FakeLink> links, bool input)
    {
        page.Children.Add(Text(title, 17, weight: FontWeight.SemiBold).Pad(0, 32, 0, 8));
        var any = false;
        foreach (var link in links)
        {
            page.Children.Add(Rule(s, link));
            any = true;
        }
        if (!any)
            page.Children.Add(Text(input ? "Nothing yet. For example: a soft tap when you press Triangle." : "Nothing yet. For example: a boom when a shotgun is fired.", 14, Dim).Pad(0, 2, 0, 8));
        page.Children.Add(Row(8, Button("Add a rule", () => s.Change(() =>
        {
            var source = Session.Sources.First(x => x.IsInput == input && !x.Lasting && (input || s.Links.All(l => l.Source != x) || x == Session.Sources[5]));
            var effect = s.EffectsFor(source).FirstOrDefault() ?? s.NewEffect(Kind.Haptic);
            s.Links.Add(s.Link = new FakeLink { Source = source, Effect = effect });
        }), enabled: !s.ReadOnly)).Pad(0, 8));
    }

    private static Border Rule(Session s, FakeLink link)
    {
        var open = s.Link == link;
        var e = link.Effect;
        var line = new Button
        {
            Focusable = false, Background = Brushes.Transparent, Padding = new Thickness(0, 11), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = Grid_("210,220,*", "Auto", Text(link.Source.Name, 15).At(0), Text(e.Name, 15, Accent, FontWeight.Medium).At(1), Text(e.Summary, 13, Dim).At(2)),
        };
        line.Click += (_, _) => { s.Link = open ? null : link; s.Refresh(); };
        var body = Column(0, line);
        if (open)
        {
            var curve = new EffectCurve(e) { Height = 120 };
            var sources = Session.Sources.Where(x => x.IsInput == link.Source.IsInput);
            var choose = Column(8, Text("When", 12, Dim), Pick(sources, link.Source, x => x.Name, x => s.Change(() =>
                {
                    link.Source = x;
                    if (x.Lasting == link.Effect.IsHaptic)
                        link.Effect = s.EffectsFor(x).FirstOrDefault() ?? s.NewEffect(x.Lasting ? Kind.Resistance : Kind.Haptic);
                }), !s.ReadOnly),
                Text("Feel", 12, Dim), Pick(s.EffectsFor(link.Source), e, x => x.Name, x => s.Change(() => link.Effect = x), !s.ReadOnly),
                Row(8, Button("New feel", () => s.Change(() => link.Effect = s.NewEffect(link.Source.Lasting ? Kind.Resistance : Kind.Haptic)), enabled: !s.ReadOnly),
                    Button("Remove rule", () => s.Change(() => { s.Links.Remove(link); s.Link = null; }), enabled: !s.ReadOnly)).Pad(0, 6));
            var shared = s.Links.Count(l => l.Effect == e);
            var edit = Column(10, Grid_("*,Auto", "Auto", Editing.Name(s, e, 16).At(0), FeelIt(s, e, primary: true).Pad(12).At(1)), curve, Sliders(s, e, curve));
            if (shared > 1)
                edit.Children.Add(Text($"Used by {shared} rules. Changes apply to all of them.", 12, Dim));
            body.Children.Add(Grid_("220,*", "Auto", choose.At(0), edit.Pad(28).At(1)).Pad(0, 6, 0, 20));
        }
        return new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = body };
    }
}
