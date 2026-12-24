using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Sense4Pc.Device.Linux;

/// <summary>
/// Shared mode: a PipeWire stream into the controller's four-channel sink, so its speaker and headset
/// jack keep working.
/// </summary>
/// <remarks>
/// In the controller's normal (HiFi) profile the visible sink only reaches the speaker or headset.
/// Below it PipeWire keeps a hidden sink with all four device channels, AUX0 to AUX3, and that is the
/// one targeted here. If it is missing the stream fails: it must never fall back to the default sink,
/// or haptics would come out of the user's speakers.
///
/// Blocks are 256 frames (5.3 ms) because the garbage collector pauses this callback for 2 to 3 ms. With 128
/// frames that made blocks late, felt as steps in a continuous Effect.
/// </remarks>
internal sealed unsafe partial class PipeWireHapticStream : HapticStream
{
    private const int DirectionOutput = 1;
    private const uint AnyTarget = 0xFFFFFFFF;

    [Flags]
    private enum StreamFlags : uint
    {
        AutoConnect = 1 << 0,
        MapBuffers = 1 << 2,
        RealtimeProcess = 1 << 4,
        DontReconnect = 1 << 7,
    }

    private enum StreamState
    {
        Error = -1,
        Unconnected = 0,
        Streaming = 3,
    }

    private readonly nint _loop;
    private readonly nint _stream;
    private readonly StreamEvents* _events;
    private GCHandle _self;

    static PipeWireHapticStream() => pw_init(0, 0);

    public PipeWireHapticStream(string cardId, HapticSource source) : base(source)
    {
        _self = GCHandle.Alloc(this);
        _events = (StreamEvents*)NativeMemory.AllocZeroed((nuint)sizeof(StreamEvents));
        _events->Version = 2;
        _events->StateChanged = &OnStateChanged;
        _events->Process = &OnProcess;
        try
        {
            _loop = pw_thread_loop_new("sense4pc-haptics", 0);
            if (_loop == 0)
                throw new IOException("can't create a PipeWire loop");

            var properties = pw_properties_new_string($$"""
                {
                  media.type = Audio, media.category = Playback, media.role = Game
                  node.name = sense4pc-haptics, node.description = "sense-4-pc haptics"
                  node.latency = 256/48000
                  target.object = alsa_output.hw_{{cardId}}_0
                  node.dont-fallback = true, node.dont-reconnect = true, node.dont-move = true
                  stream.dont-remix = true, state.restore-props = false, state.restore-target = false
                }
                """);
            _stream = pw_stream_new_simple(pw_thread_loop_get_loop(_loop), "sense-4-pc haptics", properties, _events, GCHandle.ToIntPtr(_self));
            if (_stream == 0)
                throw new IOException("can't create a PipeWire stream");

            fixed (uint* format = AudioFormat())
            {
                var parameters = format;
                var result = pw_stream_connect(_stream, DirectionOutput, AnyTarget,
                    StreamFlags.AutoConnect | StreamFlags.MapBuffers | StreamFlags.RealtimeProcess | StreamFlags.DontReconnect,
                    &parameters, 1);
                if (result < 0)
                    throw new IOException($"can't connect to PipeWire (error {-result})");
            }
            if (pw_thread_loop_start(_loop) < 0)
                throw new IOException("can't start the PipeWire loop");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>The stream's format as a SPA "pod": S16LE, 48 kHz, channels AUX0 to AUX3.</summary>
    private static uint[] AudioFormat()
    {
        const uint idType = 3, intType = 4, arrayType = 13, objectType = 15;
        uint[] body =
        [
            0x40003, 3, // Format object, for the "enumerate formats" parameter
            1, 0, 4, idType, 1, 0, // media type: audio
            2, 0, 4, idType, 1, 0, // media subtype: raw
            0x10001, 0, 4, idType, 0x103, 0, // sample format: S16LE
            0x10003, 0, 4, intType, IHapticOutput.SampleRate, 0,
            0x10004, 0, 4, intType, Channels, 0,
            0x10005, 0, 8 + 4 * Channels, arrayType, 4, idType, 0x1000, 0x1001, 0x1002, 0x1003, // AUX0-3
        ];
        return [(uint)body.Length * sizeof(uint), objectType, .. body];
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnStateChanged(nint data, StreamState old, StreamState state, nint error)
    {
        var self = (PipeWireHapticStream)GCHandle.FromIntPtr(data).Target!;
        if (state == StreamState.Streaming)
            self.MarkRunning();
        else if (state is StreamState.Error or StreamState.Unconnected)
            self.Fail(Marshal.PtrToStringUTF8(error) ?? "PipeWire closed the stream");
        else if (old == StreamState.Streaming)
            // PipeWire only pauses a playing stream when its sink goes away, e.g. when plugging in
            // headphones changes the controller's profile. It won't resume, so reopen it.
            self.Fail("the controller's audio profile changed. Reconnecting…");
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnProcess(nint data)
    {
        var self = (PipeWireHapticStream)GCHandle.FromIntPtr(data).Target!;
        var buffer = pw_stream_dequeue_buffer(self._stream);
        if (buffer == null)
            return;
        try
        {
            var target = buffer->Buffer->Datas;
            if (target->Data != null)
            {
                var frames = target->MaxSize / BytesPerFrame;
                if (buffer->Requested > 0)
                    frames = (uint)Math.Min(frames, buffer->Requested);
                self.Fill(new Span<short>(target->Data, (int)frames * Channels));
                target->Chunk->Offset = 0;
                target->Chunk->Stride = BytesPerFrame;
                target->Chunk->Size = frames * BytesPerFrame;
            }
        }
        catch (Exception ex)
        {
            // An exception must not escape into PipeWire's native thread.
            self.Fail(ex.Message);
        }
        pw_stream_queue_buffer(self._stream, buffer);
    }

    public override void Dispose()
    {
        if (_loop != 0)
            pw_thread_loop_stop(_loop);
        if (_stream != 0)
            pw_stream_destroy(_stream);
        if (_loop != 0)
            pw_thread_loop_destroy(_loop);
        NativeMemory.Free(_events);
        _self.Free();
    }

    // Layouts from pipewire/stream.h and spa/buffer/buffer.h.

    [StructLayout(LayoutKind.Explicit, Size = 96)]
    private struct StreamEvents
    {
        [FieldOffset(0)] public uint Version;
        [FieldOffset(16)] public delegate* unmanaged[Cdecl]<nint, StreamState, StreamState, nint, void> StateChanged;
        [FieldOffset(64)] public delegate* unmanaged[Cdecl]<nint, void> Process;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct PwBuffer
    {
        [FieldOffset(0)] public SpaBuffer* Buffer;
        [FieldOffset(24)] public ulong Requested;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct SpaBuffer
    {
        [FieldOffset(16)] public SpaData* Datas;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct SpaData
    {
        [FieldOffset(20)] public uint MaxSize;
        [FieldOffset(24)] public void* Data;
        [FieldOffset(32)] public SpaChunk* Chunk;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpaChunk
    {
        public uint Offset;
        public uint Size;
        public int Stride;
        public int Flags;
    }

    private const string PipeWire = "libpipewire-0.3.so.0";

    [LibraryImport(PipeWire)]
    private static partial void pw_init(nint argc, nint argv);

    [LibraryImport(PipeWire, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint pw_thread_loop_new(string name, nint properties);

    [LibraryImport(PipeWire)]
    private static partial nint pw_thread_loop_get_loop(nint loop);

    [LibraryImport(PipeWire)]
    private static partial int pw_thread_loop_start(nint loop);

    [LibraryImport(PipeWire)]
    private static partial void pw_thread_loop_stop(nint loop);

    [LibraryImport(PipeWire)]
    private static partial void pw_thread_loop_destroy(nint loop);

    [LibraryImport(PipeWire, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint pw_properties_new_string(string properties);

    [LibraryImport(PipeWire, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint pw_stream_new_simple(nint loop, string name, nint properties, StreamEvents* events, nint data);

    [LibraryImport(PipeWire)]
    private static partial int pw_stream_connect(nint stream, int direction, uint target, StreamFlags flags, uint** parameters, uint count);

    [LibraryImport(PipeWire)]
    private static partial void pw_stream_destroy(nint stream);

    [LibraryImport(PipeWire)]
    private static partial PwBuffer* pw_stream_dequeue_buffer(nint stream);

    [LibraryImport(PipeWire)]
    private static partial int pw_stream_queue_buffer(nint stream, PwBuffer* buffer);
}
