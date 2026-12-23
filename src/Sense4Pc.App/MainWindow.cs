using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Sense4Pc.App;

/// <summary>Small status window: controller connection and a live log. Closing it hides it to the tray.</summary>
internal sealed class MainWindow : Window
{
    private const int MaxLogLines = 500;
    private readonly TextBlock _status;
    private readonly TextBlock _hapticsStatus = new() { TextWrapping = TextWrapping.Wrap };
    private readonly CheckBox _exclusiveHaptics = new()
    {
        Content = "Exclusive haptics (mutes the controller's speaker and headset jack)",
    };
    private readonly ObservableCollection<string> _log = [];
    private readonly ListBox _logView;

    public MainWindow()
    {
        Title = "sense-4-pc";
        Width = 560;
        Height = 440;

        _status = new TextBlock { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold };
        _logView = new ListBox { ItemsSource = _log, FontFamily = new FontFamily("monospace"), FontSize = 12 };

        var panel = new DockPanel { Margin = new Avalonia.Thickness(12) };
        var header = new StackPanel { Spacing = 4, Margin = new Avalonia.Thickness(0, 0, 0, 8) };
        header.Children.Add(new TextBlock { Text = "Controller", Opacity = 0.7 });
        header.Children.Add(_status);
        header.Children.Add(_hapticsStatus);
        header.Children.Add(_exclusiveHaptics);
        _exclusiveHaptics.IsCheckedChanged += (_, _) => ExclusiveHapticsChanged?.Invoke(ExclusiveHaptics);
        header.Children.Add(new TextBlock { Text = "Game Events", Opacity = 0.7, Margin = new Avalonia.Thickness(0, 8, 0, 0) });
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);
        panel.Children.Add(_logView);
        Content = panel;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
    }

    public event Action<bool>? ExclusiveHapticsChanged;

    public bool ExclusiveHaptics
    {
        get => _exclusiveHaptics.IsChecked == true;
        set => _exclusiveHaptics.IsChecked = value;
    }

    public void ShowHapticsStatus(string status) => Dispatcher.UIThread.Post(() => _hapticsStatus.Text = status);

    public void ShowStatus(string status) => Dispatcher.UIThread.Post(() => _status.Text = status);

    public void Log(string line)
    {
        var stamped = $"{DateTime.Now:HH:mm:ss.fff}  {line}";
        Console.WriteLine(stamped);
        Dispatcher.UIThread.Post(() =>
        {
            _log.Add(stamped);
            while (_log.Count > MaxLogLines)
                _log.RemoveAt(0);
            _logView.ScrollIntoView(_log.Count - 1);
        });
    }

    public void ShowAndActivate()
    {
        Show();
        Activate();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        // Keep running in the tray; quit from the tray menu.
        if (!e.IsProgrammatic)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }
}
