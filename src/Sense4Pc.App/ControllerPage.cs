using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Sense4Pc.Engine;
using static Sense4Pc.App.PageStyle;

namespace Sense4Pc.App;

internal sealed class ControllerPage : DockPanel
{
    private static readonly IBrush LitRow = Brush.Parse("#634D27");
    private readonly ControllerMap _map;
    private readonly StackPanel _details = new() { Spacing = 12, Margin = new Thickness(24, 22) };
    private readonly List<LinkRow> _rows = [];
    private readonly Dictionary<Expander, List<LinkRow>> _groups = [];
    private readonly TextBlock _empty = Text("No Links", 16, Muted);
    private LinkRow? _selected;
    private Part _filter;
    private readonly Dictionary<LinkRow, (long Until, Part Parts)> _active = [];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(80) };

    private readonly ProfileDraft _draft;
    private readonly ProfileStore _store;
    private readonly StackPanel _prompt = new() { Spacing = 8, Margin = new Thickness(24, 12), IsVisible = false };
    private readonly TextBlock _errors = Text("", 14, Error);
    private readonly StackPanel _messages = new() { Spacing = 4, Margin = new Thickness(24, 0) };
    private readonly Action _refresh;
    private readonly Button _reopen;

    public ControllerPage(ProfileStore store, Action back, Action refresh, IReadOnlyList<string> warnings, Action<IReadOnlyList<string>> reportReset)
    {
        _refresh = refresh;
        _reopen = Button("Reopen Profile", refresh);
        _reopen.IsVisible = false;
        _store = store;
        _draft = store.OpenDraft();
        _timer.Tick += (_, _) => ExpireActivity();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
        var game = store.Game;
        var header = Row(Button("All games", back), Text(game.DisplayName, 20, bold: true),
            Text(game.IsBuiltIn ? "Built-in" : "Customized", 13, Muted));
        header.Margin = new Thickness(24, 12);
        var top = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 0, 8) };
        top.Children.Add(header);
        ShowErrors(store.Current.Errors.Concat(warnings));
        top.Children.Add(new ScrollViewer { MaxHeight = 96, Content = _messages });
        SetDock(top, Dock.Top);
        Children.Add(top);
        var links = new StackPanel { Spacing = 4, Margin = new Thickness(12, 6) };
        if (!game.IsBuiltIn)
            AddReset(top, header, store, reportReset);
        var effects = _draft.Effects.ToDictionary(e => e.Name);
        foreach (var link in _draft.Links)
            _rows.Add(new LinkRow(link, effects, Select));
        foreach (var name in new[] { "Weapons", "Vehicles", "Other" })
        {
            var group = _rows.Where(row => row.Event.Group == name).OrderBy(row => row.Event.Weapon)
                .ThenBy(row => row.Event.IsMoment).ToList();
            var list = new StackPanel { Spacing = 2 };
            list.Children.AddRange(group);
            var expander = new Expander
            {
                Header = Text(name, 16, bold: true), IsExpanded = true, Content = list,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = Surface, Padding = new Thickness(8),
            };
            _groups.Add(expander, group);
            links.Children.Add(expander);
        }
        links.Children.Add(_empty);
        var left = new Border
        {
            Width = 390, BorderBrush = Line, BorderThickness = new Thickness(0, 0, 1, 0),
            Child = new ScrollViewer { Content = links },
        };
        SetDock(left, Dock.Left);
        Children.Add(left);

        _map = new ControllerMap(Filter) { Margin = new Thickness(0, 18, 24, 0) };
        var right = new DockPanel();
        SetDock(_map, Dock.Top);
        right.Children.Add(_map);
        right.Children.Add(new ScrollViewer { Content = _details });
        Children.Add(right);
        Refresh();
    }

    private void AddReset(StackPanel top, StackPanel header, ProfileStore store, Action<IReadOnlyList<string>> reportReset)
    {
        header.Children.Add(Button("Reset to Built-in", () => _prompt.IsVisible = true));
        _prompt.Children.Add(Text("Reset to Built-in? This deletes the User Profile and its Sounds.", 15));
        _prompt.Children.Add(Row(Button("Cancel", () =>
        {
            _prompt.IsVisible = false;
            _reopen.IsVisible = false;
            _errors.Text = "";
            if (_draft.HasConflict)
                _refresh();
        }), Button("Reset", () =>
        {
            var problems = _draft.ResetToBuiltIn();
            if (problems.Count == 0 || store.Game.IsBuiltIn)
                reportReset(problems);
            else
            {
                _errors.Text = string.Join("\n", problems);
                _reopen.IsVisible = _draft.HasConflict;
            }
        }), _reopen));
        _prompt.Children.Add(_errors);
        top.Children.Add(_prompt);
    }

    private void ShowErrors(IEnumerable<string> errors)
    {
        _messages.Children.Clear();
        foreach (var error in errors)
            _messages.Children.Add(Text(error, 14, Error));
        _messages.IsVisible = _messages.Children.Count != 0;
    }

    public void ProfileChanged()
    {
        // A read-only page follows external edits. Keep the original draft only
        // while a reset is awaiting confirmation, so it can't delete a newer file.
        if (_draft.HasConflict && _prompt.IsVisible && !_store.Game.IsBuiltIn)
        {
            ShowErrors(_store.Current.Errors);
            _errors.Text = "The Profile changed on disk. Reopen it before resetting.";
            _reopen.IsVisible = true;
            return;
        }
        _refresh();
    }

    public void ActivateLink(LinkActivity activity)
    {
        var row = _rows.FirstOrDefault(row => row.Link == activity.Link);
        if (row is null)
            return;
        var until = Environment.TickCount64 + (row.Event.IsMoment ? 350 : 900);
        _active[row] = (until, LinkRow.PartsFor(activity.Link, activity.Grips));
        Highlight();
        if (!_timer.IsEnabled)
            _timer.Start();
    }

    private void ExpireActivity()
    {
        var now = Environment.TickCount64;
        foreach (var (row, activity) in _active)
            if (activity.Until <= now)
                _active.Remove(row);
        if (_active.Count == 0)
            _timer.Stop();
        Highlight();
    }

    private void Highlight()
    {
        var active = Part.None;
        foreach (var row in _rows)
        {
            var lit = _active.TryGetValue(row, out var activity);
            if (lit)
                active |= activity.Parts;
            row.Background = lit ? LitRow : row == _selected ? Line : Brushes.Transparent;
        }
        _map.Highlight(_selected?.Parts ?? _filter, _filter, active);
    }

    private void Filter(Part part)
    {
        _filter = part == _filter ? Part.None : part;
        _selected = null;
        Refresh();
    }

    private void Select(LinkRow row)
    {
        _selected = row;
        Refresh();
    }

    private void Refresh()
    {
        foreach (var row in _rows)
        {
            row.IsVisible = _filter == Part.None || (row.Parts & _filter) != 0;
        }
        foreach (var (group, rows) in _groups)
            group.IsVisible = _filter == Part.None || rows.Any(r => r.IsVisible);
        _empty.IsVisible = !_rows.Any(row => row.IsVisible);
        Highlight();
        _details.Children.Clear();
        if (_selected is null)
            _details.Children.Add(Text("Select a Link to see its Effects.", 16, Muted));
        else
        {
            _details.Children.Add(Text(_selected.Event.DisplayName, 22, bold: true));
            foreach (var line in _selected.Description)
                _details.Children.Add(Text(line, 16));
        }
    }
}
