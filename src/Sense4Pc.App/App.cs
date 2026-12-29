using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Sense4Pc.Contracts;
using Sense4Pc.Device;
using Sense4Pc.Engine;

namespace Sense4Pc.App;

/// <summary>
/// The tray App: wires the UDP receiver to the Engine and the Engine to the controller, and shows
/// connection status, a live log of incoming Game Events, and the Recording controls.
/// </summary>
internal sealed class App : Application
{
    private IController? _controller;
    private IHapticOutput? _haptics;
    private GameEventReceiver? _receiver;
    private MainWindow? _window;
    private RecordingSession? _session;
    private ProfileStore[] _profiles = [];
    private bool _shuttingDown;

    public override void Initialize()
    {
        Name = "sense-4-pc";
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return;

        _controller = Composition.CreateController();
        _haptics = Composition.CreateHapticOutput();
        _window = new MainWindow();
        SetUpHaptics(_haptics, _window);

        _controller.StatusChanged += _window.ShowStatus;
        _window.ShowStatus(_controller.Status);
        SetUpTray(desktop);
        _window.Show();
        desktop.ShutdownRequested += (_, _) => Shutdown();
        base.OnFrameworkInitializationCompleted();
        _ = LoadGamesAsync(_window, _controller, _haptics);
    }

    private async Task LoadGamesAsync(MainWindow window, IController controller, IHapticOutput haptics)
    {
        var stores = await Task.Run(() => ProfileStore.SupportedGames
            .Select(id => new ProfileStore(ProfileStore.DefaultFolder, id)).ToArray());
        if (_shuttingDown)
        {
            foreach (var store in stores)
                store.Dispose();
            return;
        }
        _profiles = stores;
        // The current Game Events are for GTA. Adapters do not yet identify the running game.
        var gta = stores.Single(store => store.Game.Id == "gta-v-enhanced");
        var engine = new EffectEngine(controller, haptics, gta.Current.Profile);
        gta.Changed += status => engine.Use(status.Profile);
        window.ShowGames(stores, engine);
        foreach (var store in stores)
            store.Start();
        _session = new RecordingSession(engine, window.Log);
        window.ConnectRecordingButtons(_session);
        StartReceiver(window, _session);
    }

    private void StartReceiver(MainWindow window, RecordingSession session)
    {
        try
        {
            _receiver = GameEventReceiver.Start();
            var repeats = new RepeatFilter(TimeProvider.System);
            var logLimit = new TelemetryLogLimit();
            _receiver.Received += gameEvent =>
            {
                if (repeats.IsNews(gameEvent) && logLimit.Allows(gameEvent))
                    window.Log($"← {Describe(gameEvent)}");
                session.Receive(gameEvent);
            };
            _receiver.Rejected += reason => window.Log($"✗ ignored packet: {reason}");
            _receiver.HandlerFailed += ex => window.Log($"✗ error handling Game Event: {ex.Message}");
            window.Log($"Listening for Game Events on 127.0.0.1:{_receiver.Port}");
        }
        catch (System.Net.Sockets.SocketException ex)
        {
            window.ShowReceiverError(ex.Message);
            window.Log($"✗ can't listen on 127.0.0.1:{GameEventCodec.DefaultPort}: {ex.Message}. Is sense-4-pc already running?");
        }
    }

    private static void SetUpHaptics(IHapticOutput haptics, MainWindow window)
    {
        var settings = new Settings();
        try
        {
            settings = Settings.Load();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            window.Log($"✗ can't read settings, using defaults: {ex.Message}");
        }

        haptics.StatusChanged += window.ShowHapticsStatus;
        window.ShowHapticsStatus(haptics.Status);
        haptics.Exclusive = settings.ExclusiveHaptics;
        window.ExclusiveHaptics = settings.ExclusiveHaptics;
        window.ExclusiveHapticsChanged += exclusive =>
        {
            haptics.Exclusive = exclusive;
            settings = settings with { ExclusiveHaptics = exclusive };
            try
            {
                settings.Save();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                window.Log($"✗ can't save settings: {ex.Message}");
            }
        };
    }

    private void SetUpTray(IClassicDesktopStyleApplicationLifetime desktop)
    {
        using var iconStream = typeof(App).Assembly.GetManifestResourceStream("tray.png")!;
        var show = new NativeMenuItem("Show window");
        show.Click += (_, _) => _window?.ShowAndActivate();
        var quit = new NativeMenuItem("Quit");
        quit.Click += (_, _) => desktop.Shutdown();

        var tray = new TrayIcon
        {
            Icon = new WindowIcon(iconStream),
            ToolTipText = "sense-4-pc",
            Menu = new NativeMenu { Items = { show, new NativeMenuItemSeparator(), quit } },
        };
        tray.Clicked += (_, _) => _window?.ShowAndActivate();
        TrayIcon.SetIcons(this, [tray]);
    }

    private void Shutdown()
    {
        _shuttingDown = true;
        _receiver?.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(2));
        _session?.Dispose();
        foreach (var store in _profiles)
            store.Dispose();
        (_haptics as IDisposable)?.Dispose();
        (_controller as IDisposable)?.Dispose();
    }
    internal static string Describe(GameEvent gameEvent) =>
        System.Text.Encoding.UTF8.GetString(GameEventCodec.Encode(gameEvent));
}
