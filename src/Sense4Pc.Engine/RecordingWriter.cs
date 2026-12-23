using System.Text.Json.Nodes;
using Sense4Pc.Contracts;

namespace Sense4Pc.Engine;

/// <summary>
/// Captures Game Events to a <see cref="Recording"/> file as they arrive. Safe to write to from the
/// receive thread while another thread disposes it to stop the capture.
/// </summary>
public sealed class RecordingWriter : IDisposable
{
    private readonly Lock _lock = new();
    private readonly StreamWriter _file;
    private readonly TimeProvider _clock;
    private long? _start;
    private bool _stopped;

    private RecordingWriter(StreamWriter file, TimeProvider clock) => (_file, _clock) = (file, clock);

    /// <summary>Starts a Recording at <paramref name="path"/>, which must not exist yet.</summary>
    public static RecordingWriter Create(string path, TimeProvider clock)
    {
        // Flushed per line, so a crash loses nothing already captured.
        var file = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        file.WriteLine(new JsonObject { ["schemaVersion"] = GameEventCodec.SchemaVersion }.ToJsonString());
        return new RecordingWriter(file, clock);
    }

    /// <summary>Appends a Game Event stamped with the current time. Does nothing once stopped.</summary>
    public void Write(GameEvent gameEvent)
    {
        lock (_lock)
        {
            if (_stopped)
                return;
            var now = _clock.GetTimestamp();
            _start ??= now;
            var line = new JsonObject
            {
                ["atMs"] = _clock.GetElapsedTime(_start.Value, now).TotalMilliseconds,
                ["event"] = JsonNode.Parse(GameEventCodec.Encode(gameEvent)),
            };
            _file.WriteLine(line.ToJsonString());
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _stopped = true;
            _file.Dispose();
        }
    }
}
