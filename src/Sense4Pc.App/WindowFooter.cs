using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using static Sense4Pc.App.PageStyle;

namespace Sense4Pc.App;

/// <summary>Controller settings and the live log stay available on both pages.</summary>
internal sealed class WindowFooter : StackPanel
{
    private const int MaxLogLines = 500;
    private readonly ObservableCollection<string> _log = [];
    private readonly ListBox _logView;
    private readonly Button _record = Button("Start recording", () => { });
    private readonly Button _replay = Button("Test with a Recording", () => { });
    private readonly StackPanel _events;
    private bool _controllerPage;
    private bool _replaying;
    private readonly TextBlock _status = Text("", 13, Muted);
    private readonly TextBlock _haptics = Text("", 13, Muted);
    private readonly TextBlock _receiver = Text("", 14, Error);
    private readonly CheckBox _exclusive = new()
    {
        Content = Text("Exclusive haptics (mutes the controller's speaker and headset jack)"),
        IsVisible = false,
    };

    public WindowFooter()
    {
        Background = Surface;
        Spacing = 8;
        Margin = new Thickness(0, 1, 0, 0);
        _logView = new ListBox { ItemsSource = _log, FontFamily = new FontFamily("monospace"), FontSize = 12, Height = 140 };
        _events = new StackPanel { IsVisible = false, Spacing = 6, Children = { _record, _logView } };
        var actions = Row(_replay,
            Button("Controller settings", () => _exclusive.IsVisible = !_exclusive.IsVisible),
            Button("Game Events", () =>
            {
                _events.IsVisible = !_events.IsVisible;
                if (_events.IsVisible && _log.Count > 0)
                    _logView.ScrollIntoView(_log.Count - 1);
                ShowReplay(_controllerPage);
            }));
        var bar = new DockPanel { Margin = new Thickness(20, 10) };
        DockPanel.SetDock(actions, Dock.Right);
        actions.Margin = new Thickness(16, 0, 0, 0);
        bar.Children.Add(actions);
        bar.Children.Add(new StackPanel { Spacing = 3, Children = { _status, _haptics, _receiver } });
        _receiver.IsVisible = false;
        _exclusive.Margin = _events.Margin = new Thickness(20, 0, 20, 10);
        Children.Add(bar);
        Children.Add(_exclusive);
        Children.Add(_events);
        _exclusive.IsCheckedChanged += (_, _) => ExclusiveHapticsChanged?.Invoke(ExclusiveHaptics);
        _record.IsEnabled = _replay.IsEnabled = false;
        ShowReplay(false);
    }

    public void ShowReplay(bool controllerPage)
    {
        _controllerPage = controllerPage;
        _replay.IsVisible = controllerPage || _events.IsVisible || _replaying;
    }

    public event Action<bool>? ExclusiveHapticsChanged;
    public bool ExclusiveHaptics
    {
        get => _exclusive.IsChecked == true;
        set => _exclusive.IsChecked = value;
    }

    public void ShowStatus(string status) => Dispatcher.UIThread.Post(() => _status.Text = status);
    public void ShowHapticsStatus(string status) => Dispatcher.UIThread.Post(() => _haptics.Text = status);

    public void ShowReceiverError(string error)
    {
        _receiver.Text = error;
        _receiver.IsVisible = true;
    }

    public void Connect(RecordingSession session, Window window)
    {
        _record.IsEnabled = _replay.IsEnabled = true;
        _record.Click += (_, _) =>
        {
            if (session.IsRecording) session.StopRecording();
            else session.StartRecording();
        };
        _replay.Click += async (_, _) =>
        {
            if (session.IsReplaying)
            {
                session.StopReplay();
                return;
            }
            var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Test with a Recording",
                SuggestedStartLocation = await window.StorageProvider.TryGetFolderFromPathAsync(RecordingSession.Folder),
                FileTypeFilter = [new FilePickerFileType("Recordings") { Patterns = ["*.jsonl"] }],
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path)
                await session.ReplayAsync(path);
        };
        session.Changed += () => Dispatcher.UIThread.Post(() =>
        {
            _replaying = session.IsReplaying;
            ShowReplay(_controllerPage);
            _record.Content = Text(session.IsRecording ? "Stop recording" : "Start recording");
            _replay.Content = Text(session.IsReplaying ? "Stop replay" : "Test with a Recording");
        });
    }

    public void Log(string line)
    {
        var stamped = $"{DateTime.Now:HH:mm:ss.fff}  {line}";
        Console.WriteLine(stamped);
        Dispatcher.UIThread.Post(() =>
        {
            _log.Add(stamped);
            if (_log.Count > MaxLogLines)
                _log.RemoveAt(0);
            if (_events.IsVisible)
                _logView.ScrollIntoView(_log.Count - 1);
        });
    }
}
