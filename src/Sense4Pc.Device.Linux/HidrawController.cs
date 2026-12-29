using Microsoft.Win32.SafeHandles;

namespace Sense4Pc.Device.Linux;

/// <summary>
/// The Linux <see cref="IController"/>: finds a USB DualSense among <c>/dev/hidraw*</c> and writes
/// HID output reports to it. Haptics go through <see cref="LinuxHapticOutput"/> instead.
/// It reads trigger positions and never grabs the device, so the game and Steam Input keep reading it (ADR 0001).
/// </summary>
/// <remarks>
/// Without root, opening the hidraw node needs the udev rule in <c>packaging/linux</c>; see
/// <c>docs/install/linux.md</c>.
/// </remarks>
public sealed partial class HidrawController : IController, IDisposable
{
    private const string Unplugged = "Controller unplugged; looking for a USB DualSense…";
    private const string UsbBus = "0003";
    private const string SysClassHidraw = "/sys/class/hidraw";
    private const string DevDirectory = "/dev";

    private readonly string _sysClassHidraw;
    private readonly string _devDirectory;
    private readonly Lock _lock = new();
    private readonly Timer _poll;
    private SafeFileHandle? _handle;
    private string? _devicePath;
    private string _status = "Looking for a USB DualSense…";
    private bool _disposed;
    private int _polling;

    public HidrawController(TimeSpan? pollInterval = null, string sysClassHidraw = SysClassHidraw, string devDirectory = DevDirectory)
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

    public void SetLightbar(LightbarColor color) =>
        Write(DualSenseOutputReport.UsbLightbar(color));

    private void Write(byte[] report)
    {
        SafeFileHandle handle;
        lock (_lock)
        {
            if (_handle is null)
                return;
            handle = _handle;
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
        HandleIoFailure(handle);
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

            var found = FindDualSense(_sysClassHidraw, _devDirectory);
            string? current;
            lock (_lock) current = _devicePath;

            if (current is not null && found != current)
                Disconnect(Unplugged);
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
    public static string? FindDualSense(string sysClassHidraw = SysClassHidraw, string devDirectory = DevDirectory)
    {
        if (!Directory.Exists(sysClassHidraw))
            return null;
        foreach (var entry in Directory.EnumerateDirectories(sysClassHidraw, "hidraw*").Order())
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
                && DualSenseUsb.IsDualSense(vendor: parts[1], product: parts[2]))
            {
                return Path.Combine(devDirectory, Path.GetFileName(entry));
            }
        }
        return null;
    }

    private void Connect(string devicePath)
    {
        SafeFileHandle handle;
        try
        {
            handle = File.OpenHandle(devicePath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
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
            SetStatus($"Connected: DualSense over USB ({devicePath})");
            Notify(() => ConnectionChanged?.Invoke(true));
        }
        new Thread(() => ReadInput(handle)) { IsBackground = true, Name = "DualSense input" }.Start();
    }

    private void HandleIoFailure(SafeFileHandle handle)
    {
        // A hang-up or failed write can arrive before the next device search.
        lock (_lock)
        {
            if (_handle != handle)
                return;
            var entry = Path.Combine(_sysClassHidraw, Path.GetFileName(_devicePath!), "device", "uevent");
            var status = File.Exists(entry) ? "Controller stopped responding; looking for it again…" : Unplugged;
            Disconnect(status);
        }
    }

    private void Disconnect(string status)
    {
        bool hadPositions;
        lock (_lock)
        {
            if (_handle is null)
                return;
            hadPositions = _positions.HasValue;
            _positions = null;
            _handle?.Dispose();
            _handle = null;
            _devicePath = null;
            SetStatus(status);
            if (hadPositions)
                Notify(() => PositionsChanged?.Invoke(null));
            Notify(() => ConnectionChanged?.Invoke(false));
        }
    }

    private void SetStatus(string status)
    {
        lock (_lock)
        {
            if (status == _status)
                return;
            _status = status;
            Notify(() => StatusChanged?.Invoke(status));
        }
    }

    // Queue under the state lock so notifications keep their order across input, polling
    // and failed writes. Never call the Engine while holding the controller lock.
    private readonly Queue<Action> _notifications = new();
    private bool _notifying;

    private void Notify(Action notification)
    {
        _notifications.Enqueue(notification);
        if (_notifying)
            return;
        _notifying = true;
        ThreadPool.QueueUserWorkItem(_ => DeliverNotifications());
    }

    private void DeliverNotifications()
    {
        while (true)
        {
            Action notification;
            lock (_lock)
            {
                if (!_notifications.TryDequeue(out notification!))
                {
                    _notifying = false;
                    return;
                }
            }
            notification();
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _notifications.Clear();
            _handle?.Dispose();
            _handle = null;
            _positions = null;
        }
        _poll.Dispose();
    }
}
