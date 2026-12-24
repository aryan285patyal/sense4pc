using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using static Sense4Pc.App.Prototype.Ui;

namespace Sense4Pc.App.Prototype;

/// <summary>PROTOTYPE host: the agreed main screens over fake data. See README.md in this folder.</summary>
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
            var window = new PrototypeWindow(Option(desktop.Args, "--state", FakeState.Ready), Option(desktop.Args, "--page", Page.Games));
            window.Closed += (_, _) => desktop.Shutdown();
            window.Show();
        }
        base.OnFrameworkInitializationCompleted();
    }

    private static T Option<T>(string[]? args, string name, T otherwise) where T : struct, Enum =>
        Enum.TryParse<T>(args?.SkipWhile(a => a != name).Skip(1).FirstOrDefault(), true, out var value) ? value : otherwise;
}

internal sealed class PrototypeWindow : Window
{
    private static readonly string[] Script = ["Pistol equipped", "Pistol fired", "Pistol fired", "Rifle equipped", "Rifle fired", "Rifle fired", "Rifle fired", "Shotgun equipped", "Shotgun fired", "", ""];
    private readonly DispatcherTimer _recording = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private int _step;
    private bool _leaving;

    public PrototypeWindow(FakeState state, Page page)
    {
        (Width, Height, MinWidth, MinHeight, Background) = (1180, 800, 1080, 720, Back);
        _recording.Tick += (_, _) =>
        {
            foreach (var link in Session.Links.Where(l => l.Event.Name == Script[_step % Script.Length]).ToList())
                Session.Fired?.Invoke(link.Effect, link);
            _step++;
        };
        Show(state, page);
    }

    public Session Session { get; private set; } = null!;

    /// <summary>Starts over in the given state; edits are dropped.</summary>
    public void Show(FakeState state, Page page)
    {
        var count = Enum.GetValues<FakeState>().Length;
        var session = new Session((FakeState)(((int)state + count) % count), page);
        session.Refresh = () => Dispatcher.UIThread.Post(() => { if (Session == session) Build(); });
        Session = session;
        Build();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (Session.Dirty && !_leaving)
        {
            e.Cancel = true;
            void Leave() { _leaving = true; Close(); }
            Session.Ask("Save your changes to GTA V before quitting?", ("Save", true, () => { if (Session.TrySave()) Leave(); }), ("Discard", false, Leave));
        }
        base.OnClosing(e);
    }

    private void Build()
    {
        (Session.Touched, Session.Fired, Session.Pulled) = (null, null, null);
        Title = $"PROTOTYPE sense-4-pc, {Session.State}";
        var layers = new Panel();
        layers.Children.Add(Session.Page switch { Page.Games => GamesPage.Build(Session), Page.Controller => ControllerPage.Build(Session, this), _ => DiagnosticsPage.Build(Session) });
        if (Session.Asking is { } question)
            layers.Children.Add(Shared.Dialog(question));
        Content = Grid_("*", "*,Auto", layers.At(0, 0), StateBar().At(0, 1));
        if (Session.Testing && !_recording.IsEnabled) { _step = 0; _recording.Start(); }
        if (!Session.Testing) _recording.Stop();
    }

    /// <summary>Not part of the design: switches between the fake states.</summary>
    private Border StateBar()
    {
        var states = Enum.GetValues<FakeState>();
        var pick = Shared.Pick(states.Select(x => x.ToString()), Session.State.ToString(), x => x, x => Show(Enum.Parse<FakeState>(x), Session.Page));
        pick.MinWidth = 190;
        var pull = new Slider { Maximum = 1, Value = Session.Pull, Width = 180 };
        pull.ValueChanged += (_, a) => Session.SetPull(a.NewValue);
        TextBlock Label(string text) => new() { Text = text, Foreground = Brushes.Black, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        return new Border { Background = Brush.Parse("#FFD84D"), Padding = new Thickness(12, 4), Child = Row(10, Label("PROTOTYPE, fake data. Show state:"), pick, Label("(drops your edits)"), Label("Pretend to pull the trigger:").Pad(24), pull.Pad(0, -8, 0, -8)) };
    }
}
