using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static Sense4Pc.App.Prototype.Shared;
using static Sense4Pc.App.Prototype.Ui;

namespace Sense4Pc.App.Prototype;

/// <summary>PROTOTYPE. Landing page: which game do you want to change?</summary>
internal static class GamesPage
{
    public static Control Build(Session s)
    {
        var page = Column(10, Text("Which game do you want to change?", 30, weight: FontWeight.SemiBold).Pad(0, 0, 0, 14));
        page.Width = 720;
        page.Pad(0, 64, 0, 30);
        if (s.State == FakeState.Loading)
            page.Children.Add(Loading("Loading your games…").Pad(0, 0));
        else
        {
            foreach (var game in s.Games)
                page.Children.Add(Row(s, game));
            page.Children.Add(Text("More games appear here as sense-4-pc learns to work with them.", 13, Dim).Pad(0, 8));
        }
        var foot = new Border
        {
            BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(24, 10, 24, 10),
            Child = Grid_("*,Auto", "Auto", Status(s).At(0), Ui.Row(8, SettingsButton(s), Button("Diagnostics", () => s.Go(Page.Diagnostics))).At(1)),
        };
        return Grid_("*", "Auto,*,Auto", Notices(s).At(0, 0), new ScrollViewer { Content = page }.At(0, 1), foot.At(0, 2));
    }

    private static Button Row(Session s, FakeGame game)
    {
        var about = Column(4, Text(game.Name, 20, weight: FontWeight.SemiBold), Text($"{(game.Customized ? "Customized" : "Built-in")}.  {game.Changed}", 13, Dim));
        if (game.Setup is { } setup)
            about.Children.Add(Text(setup, 13, Bad).Pad(0, 6, 0, 0));
        var arrow = Text("→", 20, Accent);
        var row = new Button
        {
            Background = Surface, Padding = new Thickness(22, 18), CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = Grid_("*,Auto", "Auto", about.At(0), arrow.Pad(20).At(1)),
        };
        row.Click += (_, _) => { if (game.Name == "GTA V") s.Go(Page.Controller); else { s.Message = "Only GTA V opens in this prototype."; s.Refresh(); } };
        return row;
    }
}
