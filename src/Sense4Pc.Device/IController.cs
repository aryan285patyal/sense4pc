namespace Sense4Pc.Device;

/// <summary>
/// A DualSense that sense-4-pc writes Effects to. The only seam between the OS-independent core
/// and OS-specific controller code (ADR 0006): one implementation per OS, and fakes in tests.
/// </summary>
public interface IController
{
    bool IsConnected { get; }

    /// <summary>Latest sample, or null until the first report and after disconnect.</summary>
    TriggerPositions? Positions { get; }

    /// <summary>Raised when either trigger moves or the sample becomes available or unavailable.</summary>
    event Action<TriggerPositions?>? PositionsChanged;

    /// <summary>Raised with the new value whenever <see cref="IsConnected"/> changes.</summary>
    event Action<bool>? ConnectionChanged;

    /// <summary>Human-readable connection status for the UI, such as why a found controller can't be opened.</summary>
    string Status { get; }

    /// <summary>Raised with the new <see cref="Status"/> whenever it changes.</summary>
    event Action<string>? StatusChanged;

    /// <summary>Applies a trigger Effect. Does nothing while the controller is disconnected.</summary>
    void SetTrigger(Trigger trigger, TriggerEffect effect);

    /// <summary>Sets the light bar without changing the triggers. Does nothing while disconnected.</summary>
    void SetLightbar(LightbarColor color);
}
