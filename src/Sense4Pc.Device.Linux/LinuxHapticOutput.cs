using System.Diagnostics;

namespace Sense4Pc.Device.Linux;

/// <summary>
/// The Linux <see cref="IHapticOutput"/>: finds a USB DualSense's sound card and keeps a stream open
/// to it, through PipeWire (shared) or ALSA (exclusive). Reopens it after the controller is replugged,
/// the mode changes, or the stream fails.
/// </summary>
public sealed class LinuxHapticOutput : IHapticOutput, IDisposable
{
    private const string AsoundDirectory = "/proc/asound";
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(3);

    private readonly ManualResetEventSlim _stop = new();
    private Thread? _supervisor;
    private volatile bool _exclusive;
    private volatile bool _available;
    private volatile string _status = "Looking for a USB DualSense…";

    public bool Exclusive
    {
        get => _exclusive;
        set => _exclusive = value;
    }

    public bool IsAvailable => _available;

    public string Status => _status;

    public event Action<string>? StatusChanged;

    public void Start(HapticSource source)
    {
        if (_supervisor is not null)
            throw new InvalidOperationException("Haptic output is already started.");
        _supervisor = new Thread(() => Supervise(source)) { IsBackground = true, Name = "haptics supervisor" };
        _supervisor.Start();
    }

    private void Supervise(HapticSource source)
    {
        HapticStream? stream = null;
        string? openCard = null;
        var openExclusive = false;
        var opened = 0L;

        do
        {
            try
            {
                var card = FindDualSenseCard();
                var exclusive = _exclusive;

                if (stream is not null)
                {
                    if (stream.State == HapticStreamState.Failed)
                        SetStatus($"Haptics unavailable: {stream.Error}");
                    var stuck = stream.State == HapticStreamState.Connecting && Stopwatch.GetElapsedTime(opened) > ConnectTimeout;
                    if (stuck)
                        SetStatus("Haptics unavailable: the controller's audio device didn't start. Trying again…");
                    if (stuck || stream.State == HapticStreamState.Failed || card != openCard || exclusive != openExclusive)
                    {
                        if (_available)
                            SetStatus("Reconnecting the DualSense audio device…");
                        stream.Dispose();
                        stream = null;
                    }
                }

                if (card is null)
                {
                    SetStatus("No USB DualSense audio device found.");
                }
                else if (stream is null)
                {
                    (openCard, openExclusive, opened) = (card, exclusive, Stopwatch.GetTimestamp());
                    stream = exclusive ? new AlsaHapticStream(card, source) : new PipeWireHapticStream(card, source);
                }
                else if (stream.State == HapticStreamState.Running)
                {
                    SetStatus(openExclusive ? "Haptics on (exclusive, ALSA)" : "Haptics on (shared, PipeWire)", available: true);
                }
            }
            catch (Exception ex)
            {
                // e.g. libpipewire isn't installed or the PipeWire service isn't running.
                SetStatus($"Haptics unavailable: {(ex as TypeInitializationException)?.InnerException?.Message ?? ex.Message}");
            }
        }
        while (!_stop.Wait(CheckInterval));

        SetStatus("Haptics stopped.");
        stream?.Dispose();
    }

    /// <summary>Returns the ALSA card ID (e.g. <c>Controller</c>) of the first USB DualSense, if any.</summary>
    private static string? FindDualSenseCard()
    {
        if (!Directory.Exists(AsoundDirectory))
            return null;
        foreach (var card in Directory.EnumerateDirectories(AsoundDirectory, "card*").Order())
        {
            try
            {
                var usbId = Path.Combine(card, "usbid");
                if (File.Exists(usbId)
                    && File.ReadAllText(usbId).Trim().Split(':') is [var vendor, var product]
                    && DualSenseUsb.IsDualSense(vendor, product))
                    return File.ReadAllText(Path.Combine(card, "id")).Trim();
            }
            catch (IOException)
            {
                // Unplugged while we were looking.
            }
        }
        return null;
    }

    private void SetStatus(string status, bool available = false)
    {
        _available = available;
        if (status == _status)
            return;
        _status = status;
        StatusChanged?.Invoke(status);
    }

    public void Dispose()
    {
        _stop.Set();
        _supervisor?.Join(TimeSpan.FromSeconds(5));
    }
}
