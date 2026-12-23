
namespace Sense4Pc.Device.Linux;

internal enum HapticStreamState
{
    Connecting,
    Running,
    Failed,
}

/// <summary>One open connection to the controller's audio device. Once failed, it is thrown away and reopened.</summary>
internal abstract class HapticStream(HapticSource source) : IDisposable
{
    /// <summary>S16LE, four channels: speaker/headset left and right, then left and right grip.</summary>
    protected const int Channels = 4;
    protected const int BytesPerFrame = Channels * sizeof(short);

    private float[] _haptics = new float[4096];
    private volatile HapticStreamState _state;
    private volatile string? _error;

    public HapticStreamState State => _state;
    public string? Error => _error;

    protected void MarkRunning() => _state = HapticStreamState.Running;

    protected void Fail(string error)
    {
        _error = error;
        _state = HapticStreamState.Failed;
    }

    /// <summary>Fills whole device frames: silence for the speaker and headset, haptics for the grips.</summary>
    protected void Fill(Span<short> device)
    {
        var frames = device.Length / Channels;
        if (_haptics.Length < frames * 2)
            _haptics = new float[frames * 2];
        var haptics = _haptics.AsSpan(0, frames * 2);
        source(haptics);

        device.Clear();
        for (var i = 0; i < frames; i++)
        {
            device[i * Channels + 2] = ToSample(haptics[i * 2]);
            device[i * Channels + 3] = ToSample(haptics[i * 2 + 1]);
        }
    }

    private static short ToSample(float value) => (short)(Math.Clamp(value, -1f, 1f) * short.MaxValue);

    public abstract void Dispose();
}
