namespace Sense4Pc.Device;

/// <summary>
/// Fills <paramref name="samples"/> with the next haptic samples: 48 kHz, interleaved left grip then
/// right grip, -1 to 1. Called on the output's audio thread, so it must be quick and never block.
/// </summary>
public delegate void HapticSource(Span<float> samples);

/// <summary>
/// The DualSense's haptic actuators, which are driven as audio rather than HID (ADR 0002). Like
/// <see cref="IController"/>, one implementation per OS and fakes in tests.
/// </summary>
public interface IHapticOutput
{
    const int SampleRate = 48000;

    /// <summary>
    /// Takes the controller's audio device for sense-4-pc alone. Can lower latency, but silences the
    /// controller's speaker and headset jack. Can be changed at any time.
    /// </summary>
    bool Exclusive { get; set; }

    /// <summary>Whether the device is ready to play a haptic Effect.</summary>
    bool IsAvailable { get; }

    /// <summary>Human-readable status for the UI.</summary>
    string Status { get; }

    /// <summary>Raised with the new <see cref="Status"/> whenever it changes.</summary>
    event Action<string>? StatusChanged;

    /// <summary>Starts pulling samples from <paramref name="source"/>, now and after every reconnect.</summary>
    void Start(HapticSource source);
}
