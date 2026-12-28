using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Sense4Pc.Engine;
using static Sense4Pc.App.PageStyle;

namespace Sense4Pc.App;

/// <summary>One landing page and one open Profile. The tray keeps the current page when hidden.</summary>
internal sealed class GamePages : ContentControl
{
    private IReadOnlyList<ProfileStore> _stores = [];
    private ProfileStore? _selected;
    private IReadOnlyList<string> _resetWarnings = [];
    private static StackPanel GameList() => new() { MaxWidth = 720, Spacing = 16, Margin = new Thickness(32, 58) };

    public GamePages()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = new StackPanel
        {
            Margin = new Thickness(36),
            Spacing = 16,
            Children = { Text("Loading games…", 20), new ProgressBar { IsIndeterminate = true } },
        };
    }

    public event Action<bool>? PageChanged;

    public void ShowGames(IReadOnlyList<ProfileStore> stores, EffectEngine? engine)
    {
        _stores = stores;
        if (engine != null)
            engine.LinkActivated += activity => Dispatcher.UIThread.Post(() =>
            {
                if (Content is ControllerPage page)
                    page.ActivateLink(activity);
            });
        foreach (var store in stores)
            store.Changed += _ => Dispatcher.UIThread.Post(() =>
            {
                if (_selected == null)
                    Refresh();
                else if (store == _selected && Content is ControllerPage page)
                    page.ProfileChanged();
            });
        Open(null);
    }

    private void Open(ProfileStore? store)
    {
        _selected = store;
        _resetWarnings = [];
        PageChanged?.Invoke(store != null);
        Refresh();
    }

    private void Refresh()
    {
        if (_selected is { } store)
        {
            Content = new ControllerPage(store, () => Open(null), Refresh, _resetWarnings, problems =>
            {
                _resetWarnings = problems;
                Refresh();
            });
            return;
        }

        var games = GameList();
        games.Children.Add(Text("Which game do you want to change?", 28, bold: true));
        foreach (var item in _stores)
        {
            var game = item.Game;
            var changed = game.LastChangedUtc is { } date ? $"  ·  Changed {date.ToLocalTime():g}" : "";
            var info = new StackPanel { Spacing = 5 };
            info.Children.Add(Text(game.DisplayName, 20, bold: true));
            info.Children.Add(Text((game.IsBuiltIn ? "Built-in" : "Customized") + changed, 14, Muted));
            foreach (var error in item.Current.Errors)
                info.Children.Add(Text(error, 14, Error));
            var card = new DockPanel();
            var arrow = Text("→", 22, Accent);
            DockPanel.SetDock(arrow, Dock.Right);
            card.Children.Add(arrow);
            card.Children.Add(info);
            var button = new Button
            {
                Content = card, Background = Surface, Padding = new Thickness(22, 18),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                CornerRadius = new CornerRadius(8),
            };
            button.Click += (_, _) => Open(item);
            games.Children.Add(button);
        }
        Content = new ScrollViewer { Content = games };
    }
}
