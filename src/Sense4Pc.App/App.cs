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
    private ProfileStore? _profiles;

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
        if (Composition.IsSteamInputDisabledForGta())
            _window.Log("⚠ Steam Input is disabled for GTA V Enhanced. In Steam, open Properties → Controller and enable Steam Input so GTA doesn't override trigger Effects.");
        SetUpHaptics(_haptics, _window);
        // The only game so far. Choosing by running game needs a Game Adapter to say which one it is.
        _profiles = new ProfileStore(ProfileStore.DefaultFolder, "gta-v-enhanced");
        var engine = new EffectEngine(_controller, _haptics, _profiles.Current.Profile);
        _profiles.Changed += status => engine.Use(status.Profile);
        _window.ProfilePanel.Connect(_profiles, _window.Log);
        _profiles.Start();
        _session = new RecordingSession(engine, _window.Log);
        _window.ConnectRecordingButtons(_session);
        _controller.StatusChanged += _window.ShowStatus;
        _window.ShowStatus(_controller.Status);

        try
        {
            _receiver = GameEventReceiver.Start();
            var repeats = new RepeatFilter(TimeProvider.System);
            var logLimit = new TelemetryLogLimit();
            _receiver.Received += gameEvent =>
            {
                if (repeats.IsNews(gameEvent) && logLimit.Allows(gameEvent))
                    _window.Log($"← {Describe(gameEvent)}");
                _session.Receive(gameEvent);
            };
            _receiver.Rejected += reason => _window.Log($"✗ ignored packet: {reason}");
            _receiver.HandlerFailed += ex => _window.Log($"✗ error handling Game Event: {ex.Message}");
            _window.Log($"Listening for Game Events on 127.0.0.1:{_receiver.Port}");
        }
        catch (System.Net.Sockets.SocketException ex)
        {
            _window.Log($"✗ can't listen on 127.0.0.1:{GameEventCodec.DefaultPort}: {ex.Message}. Is sense-4-pc already running?");
        }

        SetUpTray(desktop);
        _window.Show();
        desktop.ShutdownRequested += (_, _) => Shutdown();
        base.OnFrameworkInitializationCompleted();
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
        _receiver?.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(2));
        _session?.Dispose();
        _profiles?.Dispose();
        (_haptics as IDisposable)?.Dispose();
        (_controller as IDisposable)?.Dispose();
    }
    internal static string Describe(GameEvent gameEvent) =>
        System.Text.Encoding.UTF8.GetString(GameEventCodec.Encode(gameEvent));
}
