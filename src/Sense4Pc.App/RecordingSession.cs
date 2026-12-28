using Sense4Pc.Contracts;
using Sense4Pc.Engine;

namespace Sense4Pc.App;

/// <summary>
/// Sits between the receiver and the Engine: captures incoming Game Events to a Recording, and
/// replays Recordings through the Engine. Start and stop from the UI thread; <see cref="Receive"/>
/// comes from the receive thread.
/// </summary>
internal sealed class RecordingSession(EffectEngine engine, Action<string> log) : IDisposable
{
    private readonly TelemetryLogLimit _logLimit = new();
    private volatile RecordingWriter? _writer;
    private volatile CancellationTokenSource? _replay;

    /// <summary>Where new Recordings are saved.</summary>
    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "sense4pc", "recordings");

    public bool IsRecording => _writer is not null;

    public bool IsReplaying => _replay is not null;

    /// <summary><see cref="IsRecording"/> or <see cref="IsReplaying"/> changed. Raised on any thread.</summary>
    public event Action? Changed;

    /// <summary>
    /// Takes a live Game Event. It reaches the Engine unless a Recording is replaying, so a running
    /// game can't fight the replayed one over the controller.
    /// </summary>
    public void Receive(GameEvent gameEvent)
    {
        try
        {
            _writer?.Write(gameEvent);
        }
        catch (IOException ex)
        {
            log($"✗ recording stopped: {ex.Message}");
            StopRecording();
        }

        if (!IsReplaying)
            engine.Handle(gameEvent);
    }

    public void StartRecording()
    {
        if (IsRecording)
            return;
        try
        {
            Directory.CreateDirectory(Folder);
            var path = Path.Combine(Folder, $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}.jsonl");
            _writer = RecordingWriter.Create(path, TimeProvider.System);
            log($"● recording to {path}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log($"✗ can't start recording: {ex.Message}");
        }
        Changed?.Invoke();
    }

    public void StopRecording()
    {
        if (Interlocked.Exchange(ref _writer, null) is not { } writer)
            return;
        try
        {
            writer.Dispose();
            log("■ recording stopped");
        }
        catch (IOException ex)
        {
            log($"✗ error closing the Recording: {ex.Message}");
        }
        Changed?.Invoke();
    }

    /// <summary>Replays the Recording at <paramref name="path"/>; completes when it ends, is stopped or fails.</summary>
    public async Task ReplayAsync(string path)
    {
        if (IsReplaying)
            return;
        using var replay = new CancellationTokenSource();
        _replay = replay;
        Changed?.Invoke();
        try
        {
            var recording = await Task.Run(() => Recording.Load(path));
            log($"▶ replaying {recording.Events.Count} Game Events from {Path.GetFileName(path)}");
            var repeats = new RepeatFilter(TimeProvider.System);
            await Task.Run(() => recording.ReplayAsync(e => Replay(e, repeats), TimeProvider.System, replay.Token));
            log("■ replay finished");
        }
        catch (OperationCanceledException)
        {
            log("■ replay stopped");
        }
        catch (Exception ex)
        {
            log($"✗ can't replay {Path.GetFileName(path)}: {ex.Message}");
        }
        finally
        {
            _replay = null;
            Changed?.Invoke();
        }
    }

    public void StopReplay() => _replay?.Cancel();

    public void Dispose()
    {
        StopReplay();
        StopRecording();
    }

    private void Replay(GameEvent gameEvent, RepeatFilter repeats)
    {
        if (repeats.IsNews(gameEvent) && _logLimit.Allows(gameEvent))
            log($"▶ {App.Describe(gameEvent)}");
        engine.Handle(gameEvent);
    }
}
