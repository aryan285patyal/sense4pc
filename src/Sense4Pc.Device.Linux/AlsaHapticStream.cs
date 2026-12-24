using System.Runtime.InteropServices;

namespace Sense4Pc.Device.Linux;

/// <summary>Exclusive mode: writes straight to the controller's ALSA device, which nothing else can use meanwhile.</summary>
internal sealed unsafe partial class AlsaHapticStream : HapticStream
{
    private const int PeriodFrames = 48; // 1 ms
    private const uint LatencyMicroseconds = 4_000;
    private const int FormatS16LittleEndian = 2;
    private const int AccessInterleaved = 3;
    private const int OpenNonBlocking = 1;
    private const int DeviceBusy = -16;

    private readonly string _device;
    private readonly Thread _thread;
    private volatile bool _stop;

    public AlsaHapticStream(string cardId, HapticSource source) : base(source)
    {
        _device = $"hw:CARD={cardId},DEV=0";
        _thread = new Thread(Run) { IsBackground = true, Name = "haptics (ALSA)" };
        _thread.Start();
    }

    private void Run()
    {
        nint pcm = 0;
        try
        {
            Check(snd_pcm_open(out pcm, _device, stream: 0, OpenNonBlocking), "open"); // so a busy device fails instead of hanging
            Check(snd_pcm_nonblock(pcm, nonBlocking: 0), "configure");
            Check(snd_pcm_set_params(pcm, FormatS16LittleEndian, AccessInterleaved, Channels,
                IHapticOutput.SampleRate, softResample: 0, LatencyMicroseconds), "configure");
            MarkRunning();

            Span<short> period = stackalloc short[PeriodFrames * Channels];
            while (!_stop)
            {
                Fill(period);
                fixed (short* data = period)
                {
                    var written = snd_pcm_writei(pcm, data, PeriodFrames);
                    if (written < 0)
                        Check(snd_pcm_recover(pcm, (int)written, silent: 1), "write to");
                }
            }
        }
        catch (Exception ex)
        {
            Fail(ex.Message);
        }
        finally
        {
            if (pcm != 0)
                snd_pcm_close(pcm);
        }
    }

    private void Check(int result, string action)
    {
        if (result == DeviceBusy)
            throw new IOException("another program is using the controller's audio. Waiting for it to be free…");
        if (result < 0)
            throw new IOException($"can't {action} {_device}: {Marshal.PtrToStringUTF8(snd_strerror(result))}");
    }

    public override void Dispose()
    {
        _stop = true;
        _thread.Join(TimeSpan.FromSeconds(2));
    }

    private const string Alsa = "libasound.so.2";

    [LibraryImport(Alsa, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int snd_pcm_open(out nint pcm, string name, int stream, int mode);

    [LibraryImport(Alsa)]
    private static partial int snd_pcm_nonblock(nint pcm, int nonBlocking);

    [LibraryImport(Alsa)]
    private static partial int snd_pcm_set_params(nint pcm, int format, int access, uint channels, uint rate, int softResample, uint latency);

    [LibraryImport(Alsa)]
    private static partial nint snd_pcm_writei(nint pcm, short* buffer, nuint frames);

    [LibraryImport(Alsa)]
    private static partial int snd_pcm_recover(nint pcm, int error, int silent);

    [LibraryImport(Alsa)]
    private static partial int snd_pcm_close(nint pcm);

    [LibraryImport(Alsa)]
    private static partial nint snd_strerror(int error);
}
