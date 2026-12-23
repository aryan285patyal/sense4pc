using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using static Sense4Pc.App.Prototype.Editing;
using static Sense4Pc.App.Prototype.Ui;

namespace Sense4Pc.App.Prototype;

/// <summary>PROTOTYPE B, Controller map: pick a part of the controller to see and change what it does.</summary>
internal static class VariantB
{
    public const string Name = "Controller map";

    private const string Body = "M 118,92 C 150,72 190,74 206,84 L 314,84 C 330,74 370,72 402,92 C 440,118 478,226 482,300 C 484,346 436,356 412,318 C 394,290 380,262 352,262 L 168,262 C 140,262 126,290 108,318 C 84,356 36,346 38,300 C 42,226 80,118 118,92 Z";

    public static Control Build(Session s)
    {
        var top = new Border { Background = Surface, Padding = new Thickness(24, 12), Child = Grid_("Auto,*,Auto", "Auto", Text(s.Game, 20, weight: FontWeight.SemiBold).At(0), Status(s).Pad(24).At(1), SaveBar(s).At(2)) };
        var map = new Viewbox { Child = Map(s), Margin = new Thickness(20, 20, 20, 70), MaxWidth = 640 };
        Control panel = s.State == FakeState.Loading ? Loading("Loading your Profile…") : new ScrollViewer { Content = PartPanel(s).Pad(24, 22, 24, 80) };
        var side = new Border { BorderBrush = Line, BorderThickness = new Thickness(1, 0, 0, 0), Child = panel };
        return Grid_("*", "Auto,Auto,*", top.At(0, 0), Notices(s).At(0, 1), Grid_("*,430", "*", map.At(0), side.At(1)).At(0, 2));
    }

    private static Canvas Map(Session s)
    {
        var canvas = new Canvas { Width = 520, Height = 370 };
        canvas.Children.Add(new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(Body), Fill = Surface, Stroke = s.Connected ? Dim : Line, StrokeThickness = 2 });
        void Shape(Control shape, double x, double y) { Canvas.SetLeft(shape, x); Canvas.SetTop(shape, y); canvas.Children.Add(shape); }
        Border Box(double w, double h, double r) => new() { Width = w, Height = h, CornerRadius = new CornerRadius(r), BorderBrush = Line, BorderThickness = new Thickness(2) };
        Shape(Box(116, 68, 10), 202, 96);
        Shape(Box(54, 54, 27), 174, 186);
        Shape(Box(54, 54, 27), 292, 186);
        Shape(Box(56, 56, 12), 110, 118);

        void Spot(Part part, string label, double x, double y, double w, double h, double radius)
        {
            var count = s.LinksAt(part).Count();
            var on = s.Part == part;
            var spot = new Button
            {
                Focusable = false, Width = w, Height = h, CornerRadius = new CornerRadius(radius), Padding = new Thickness(0),
                Background = on ? Accent : Line, BorderBrush = Accent, BorderThickness = new Thickness(count > 0 ? 2 : 0),
                HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center,
                Content = new TextBlock { Text = $"{label}\n{(count == 0 ? "nothing" : count == 1 ? "1 feel" : $"{count} feels")}", FontSize = 12, TextAlignment = TextAlignment.Center, Foreground = on ? Back : Ink },
            };
            spot.Click += (_, _) => { s.Part = part; s.Link = s.LinksAt(part).FirstOrDefault(); s.Refresh(); };
            Shape(spot, x, y);
        }
        Spot(Part.L2, "L2", 104, 20, 88, 46, 14);
        Spot(Part.R2, "R2", 328, 20, 88, 46, 14);
        Spot(Part.Buttons, "Buttons", 350, 112, 72, 72, 36);
        Spot(Part.Grips, "Left grip", 48, 246, 70, 66, 26);
        Spot(Part.Grips, "Right grip", 402, 246, 70, 66, 26);
        return canvas;
    }

    private static StackPanel PartPanel(Session s)
    {
        var (title, about) = s.Part switch
        {
            Part.R2 => ("R2 trigger", "Can push back against your finger."),
            Part.L2 => ("L2 trigger", "Can push back against your finger."),
            Part.Grips => ("Grips", "Buzz in both hands."),
            _ => ("Buttons", "Can set off a buzz in the grips."),
        };
        var panel = Column(10, Text(title, 26, weight: FontWeight.SemiBold), Text(about, 13, Dim));
        var links = s.LinksAt(s.Part).ToList();
        if (links.Count == 0)
            panel.Children.Add(Text("Nothing set up here yet.", 14).Pad(0, 12));
        var selected = links.Contains(s.Link!) ? s.Link : links.FirstOrDefault();
        var tabs = new WrapPanel();
        foreach (var link in links)
        {
            var tab = Button(link.Source.Name, () => { s.Link = link; s.Refresh(); }, primary: link == selected);
            tabs.Children.Add(tab.Pad(0, 6, 6));
        }
        tabs.Children.Add(Button("+ Add", () => s.Change(() =>
        {
            var haptic = s.Part is Part.Grips or Part.Buttons;
            var effect = s.NewEffect(haptic ? Kind.Haptic : Kind.Resistance);
            if (!haptic) effect.Trigger = s.Part;
            var source = Session.Sources.First(x => s.Part == Part.Buttons ? x.Part == Part.Buttons : x.Lasting != haptic);
            s.Links.Add(s.Link = new FakeLink { Source = source, Effect = effect });
        }), enabled: !s.ReadOnly).Pad(0, 6));
        panel.Children.Add(tabs);

        if (selected is not null)
        {
            var e = selected.Effect;
            var curve = new EffectCurve(e) { Height = 110 };
            panel.Children.Add(Grid_("60,*", "Auto,Auto",
                Text("When", 13, Dim).At(0, 0), Pick(s.SourcesFor(e), selected.Source, x => x.ToString(), x => s.Change(() => selected.Source = x), !s.ReadOnly).Pad(0, 4).At(1, 0),
                Text("Feel", 13, Dim).At(0, 1), Pick(s.EffectsFor(selected.Source), e, x => x.Name, x => s.Change(() => selected.Effect = x), !s.ReadOnly).Pad(0, 4).At(1, 1)));
            panel.Children.Add(Editing.Name(s, e, 16));
            panel.Children.Add(curve);
            panel.Children.Add(Sliders(s, e, curve));
            panel.Children.Add(Row(8, FeelIt(s, e, primary: true), Button("Remove", () => s.Change(() => { s.Links.Remove(selected); s.Link = null; }), enabled: !s.ReadOnly)));
        }
        if (s.Part != Part.Buttons)
        {
            panel.Children.Add(Text("For every game", 15, weight: FontWeight.SemiBold).Pad(0, 18));
            panel.Children.Add(Settings(s, s.Part));
        }
        return panel;
    }
}
