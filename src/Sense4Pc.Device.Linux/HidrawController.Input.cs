using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Sense4Pc.Device.Linux;

public sealed partial class HidrawController
{
    private TriggerPositions? _positions;

    public TriggerPositions? Positions
    {
        get { lock (_lock) return _positions; }
    }

    public event Action<TriggerPositions?>? PositionsChanged;

    // A bounded poll lets the reader stop even when the controller stops sending reports.
    // Keep the descriptor alive across poll and read so reconnect cannot reuse it mid-read.
    private unsafe void ReadInput(SafeFileHandle handle)
    {
        var buffer = stackalloc byte[DualSenseInputReport.UsbLength];
        var retained = false;
        try
        {
            handle.DangerousAddRef(ref retained);
            var descriptor = new PollDescriptor { File = handle.DangerousGetHandle().ToInt32(), Events = 1 };
            while (true)
            {
                lock (_lock)
                    if (_handle != handle)
                        return;
                var ready = Poll(ref descriptor, 1, 100);
                if (ready == 0 || (ready < 0 && Marshal.GetLastPInvokeError() == 4)) // EINTR
                    continue;
                if (ready < 0 || descriptor.Returned != 1)
                    break;
                var count = Read(descriptor.File, buffer, DualSenseInputReport.UsbLength);
                if (count < 0 && Marshal.GetLastPInvokeError() == 4)
                    continue;
                if (count <= 0)
                    break;
                if (DualSenseInputReport.ReadPositions(new ReadOnlySpan<byte>(buffer, (int)count)) is { } sample)
                    Publish(handle, sample);
            }
            Disconnect("Controller stopped responding; looking for it again…", handle);
        }
        catch (ObjectDisposedException) when (!retained)
        {
            // Disconnected before the reader started.
        }
        finally
        {
            if (retained)
                handle.DangerousRelease();
        }
    }

    private void Publish(SafeFileHandle handle, TriggerPositions sample)
    {
        lock (_lock)
        {
            if (_handle != handle || _positions == sample)
                return;
            _positions = sample;
            Notify(() => PositionsChanged?.Invoke(sample));
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PollDescriptor
    {
        public int File;
        public short Events;
        public short Returned;
    }

    [LibraryImport("libc", EntryPoint = "poll", SetLastError = true)]
    private static partial int Poll(ref PollDescriptor descriptor, nuint count, int timeoutMs);

    [LibraryImport("libc", EntryPoint = "read", SetLastError = true)]
    private static unsafe partial nint Read(int file, byte* buffer, nuint length);
}
