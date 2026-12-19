using Microsoft.Win32.SafeHandles;

namespace Sense4Pc.Device.Linux;

/// <summary>
/// The Linux <see cref="IController"/>: finds a USB DualSense among <c>/dev/hidraw*</c> and writes
/// HID output reports to it. This is the only code that touches the controller on Linux (ADR 0006).
/// It only writes and never grabs the device, so the game and Steam Input keep reading it (ADR 0001).
/// </summary>
/// <remarks>
/// Without root, opening the hidraw node needs the udev rule in <c>packaging/linux</c>; see
/// <c>docs/install/linux.md</c>.
/// </remarks>
public sealed class HidrawController : IController, IDisposable
{
    private const string SonyVendor = "0000054C";
    private const string UsbBus = "0003";
    private static readonly string[] DualSenseProducts = ["00000CE6", "00000DF2"]; // DualSense, DualSense Edge

    private readonly string _sysClassHidraw;
    private readonly string _devDirectory;
    private readonly Lock _lock = new();
    private readonly Timer _poll;
    private SafeFileHandle? _handle;
    private string? _devicePath;
    private string _status = "Looking for a USB DualSense…";
    private bool _disposed;
    private int _polling;

    public HidrawController(TimeSpan? pollInterval = null, string sysClassHidraw = "/sys/class/hidraw", string devDirectory = "/dev")
    {
        _sysClassHidraw = sysClassHidraw;
        _devDirectory = devDirectory;
        var interval = pollInterval ?? TimeSpan.FromSeconds(1);
        _poll = new Timer(_ => Poll(), null, TimeSpan.Zero, interval);
    }

    public bool IsConnected
    {
        get { lock (_lock) return _handle is not null; }
    }

    public string Status
    {
        get { lock (_lock) return _status; }
    }

    public event Action<bool>? ConnectionChanged;
    public event Action<string>? StatusChanged;

    public void SetTrigger(Trigger trigger, TriggerEffect effect) =>
        Write(DualSenseOutputReport.UsbTrigger(trigger, effect));

    private void Write(byte[] report)
    {
        lock (_lock)
        {
            if (_handle is null)
                return;
            try
            {
                // hidraw is not seekable, so the offset is ignored.
                RandomAccess.Write(_handle, report, fileOffset: 0);
                return;
            }
            catch (IOException)
            {
                // Unplugged between polls; fall through to disconnect.
            }
        }
        Disconnect("Controller stopped responding; looking for it again…");
    }

    private void Poll()
    {
        // Timer callbacks can overlap if a poll runs long; never run two at once.
        if (Interlocked.Exchange(ref _polling, 1) == 1)
            return;
        try
        {
            lock (_lock)
            {
                if (_disposed)
                    return;
            }

            var found = FindDualSense();
            string? current;
            lock (_lock) current = _devicePath;

            if (current is not null && found != current)
                Disconnect("Controller unplugged; looking for a USB DualSense…");
            if (found is not null && found != current)
                Connect(found);
            if (found is null && current is null)
                SetStatus("No USB DualSense found. Plug one in with a USB cable.");
        }
        catch (Exception ex)
        {
            SetStatus($"Error looking for the controller: {ex.Message}");
        }
        finally
        {
            Volatile.Write(ref _polling, 0);
        }
    }

    /// <summary>Returns the <c>/dev/hidrawN</c> path of the first USB DualSense, if any.</summary>
    private string? FindDualSense()
    {
        if (!Directory.Exists(_sysClassHidraw))
            return null;
        foreach (var entry in Directory.EnumerateDirectories(_sysClassHidraw, "hidraw*").Order())
        {
            var uevent = Path.Combine(entry, "device", "uevent");
            if (!File.Exists(uevent))
                continue;
            var hidId = File.ReadLines(uevent).FirstOrDefault(line => line.StartsWith("HID_ID=", StringComparison.Ordinal));
            if (hidId is null)
                continue;
            // HID_ID=bus:vendor:product, e.g. 0003:0000054C:00000CE6
            var parts = hidId["HID_ID=".Length..].Split(':');
            if (parts.Length == 3
                && parts[0].Equals(UsbBus, StringComparison.OrdinalIgnoreCase)
                && parts[1].Equals(SonyVendor, StringComparison.OrdinalIgnoreCase)
                && DualSenseProducts.Contains(parts[2], StringComparer.OrdinalIgnoreCase))
            {
                return Path.Combine(_devDirectory, Path.GetFileName(entry));
            }
        }
        return null;
    }

    private void Connect(string devicePath)
    {
        SafeFileHandle handle;
        try
        {
            handle = File.OpenHandle(devicePath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
        }
        catch (UnauthorizedAccessException)
        {
            SetStatus($"Found a DualSense at {devicePath} but can't open it. Install the udev rule (docs/install/linux.md) and replug.");
            return;
        }
        catch (IOException ex)
        {
            SetStatus($"Found a DualSense at {devicePath} but can't open it: {ex.Message}");
            return;
        }

        lock (_lock)
        {
            if (_disposed)
            {
                handle.Dispose();
                return;
            }
            _handle = handle;
            _devicePath = devicePath;
        }
        SetStatus($"Connected: DualSense over USB ({devicePath})");
        ConnectionChanged?.Invoke(true);
    }

    private void Disconnect(string status)
    {
        bool wasConnected;
        lock (_lock)
        {
            wasConnected = _handle is not null;
            _handle?.Dispose();
            _handle = null;
            _devicePath = null;
        }
        SetStatus(status);
        if (wasConnected)
            ConnectionChanged?.Invoke(false);
    }

    private void SetStatus(string status)
    {
        lock (_lock)
        {
            if (status == _status)
                return;
            _status = status;
        }
        StatusChanged?.Invoke(status);
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _handle?.Dispose();
            _handle = null;
        }
        _poll.Dispose();
    }
}
