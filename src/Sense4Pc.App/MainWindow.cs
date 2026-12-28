using Avalonia.Controls;
using Avalonia.Styling;
using Sense4Pc.Engine;

namespace Sense4Pc.App;

internal sealed class MainWindow : Window
{
    private readonly GamePages _pages = new();
    private readonly WindowFooter _footer = new();

    public MainWindow()
    {
        Title = "sense-4-pc";
        Width = 1100;
        Height = 740;
        MinWidth = 820;
        MinHeight = 520;
        Background = PageStyle.Background;
        RequestedThemeVariant = ThemeVariant.Dark;
        _pages.PageChanged += _footer.ShowReplay;
        DockPanel.SetDock(_footer, Dock.Bottom);
        Content = new DockPanel { Children = { _footer, _pages } };
    }

    public void ShowGames(IReadOnlyList<ProfileStore> stores, EffectEngine? engine = null) => _pages.ShowGames(stores, engine);
    public void ShowReceiverError(string error) => _footer.ShowReceiverError(error);
    public void ShowStatus(string status) => _footer.ShowStatus(status);
    public void ShowHapticsStatus(string status) => _footer.ShowHapticsStatus(status);
    public void Log(string line) => _footer.Log(line);
    public void ConnectRecordingButtons(RecordingSession session) => _footer.Connect(session, this);

    public event Action<bool>? ExclusiveHapticsChanged
    {
        add => _footer.ExclusiveHapticsChanged += value;
        remove => _footer.ExclusiveHapticsChanged -= value;
    }

    public bool ExclusiveHaptics
    {
        get => _footer.ExclusiveHaptics;
        set => _footer.ExclusiveHaptics = value;
    }

    public void ShowAndActivate()
    {
        Show();
        Activate();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!e.IsProgrammatic)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }
}
