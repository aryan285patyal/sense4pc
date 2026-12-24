using System.Buffers.Binary;
using Sense4Pc.Device;

namespace Sense4Pc.Engine;

/// <summary>Reads short WAV files for haptic clips: PCM (16, 24 or 32 bit) or 32-bit float, mono or stereo, any sample rate.</summary>
internal static class WavFile
{
    private const int MaxSeconds = 10;
    private const int MaxBytes = 16 * 1024 * 1024;
    private const int Pcm = 1, Float = 3, Extensible = 0xFFFE;

    /// <summary>Samples at the haptic sample rate, interleaved left then right. Mono is copied to both.</summary>
    /// <exception cref="InvalidDataException">The file can't be used; the message says why.</exception>
    public static float[] Read(string path)
    {
        if (new FileInfo(path).Length > MaxBytes)
            throw new InvalidDataException("the file is too large");
        var file = File.ReadAllBytes(path).AsSpan();
        if (file.Length < 12 || !file[..4].SequenceEqual("RIFF"u8) || !file[8..12].SequenceEqual("WAVE"u8))
            throw new InvalidDataException("not a WAV file");

        ReadOnlySpan<byte> format = default, data = default;
        for (var rest = (ReadOnlySpan<byte>)file[12..]; rest.Length >= 8;)
        {
            var length = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(rest[4..]), (uint)(rest.Length - 8));
            if (rest[..4].SequenceEqual("fmt "u8))
                format = rest.Slice(8, length);
            else if (rest[..4].SequenceEqual("data"u8))
                data = rest.Slice(8, length);
            rest = rest[Math.Min(rest.Length, 8 + length + length % 2)..];
        }
        if (format.Length < 16)
            throw new InvalidDataException("not a WAV file");

        int encoding = BinaryPrimitives.ReadUInt16LittleEndian(format);
        int channels = BinaryPrimitives.ReadUInt16LittleEndian(format[2..]);
        var sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(format[4..]);
        int bits = BinaryPrimitives.ReadUInt16LittleEndian(format[14..]);
        if (encoding == Extensible && format.Length >= 26)
            encoding = BinaryPrimitives.ReadUInt16LittleEndian(format[24..]);
        if ((encoding, bits) is not ((Pcm, 16) or (Pcm, 24) or (Pcm, 32) or (Float, 32)))
            throw new InvalidDataException("only 16, 24 and 32-bit PCM and 32-bit float WAV files work");
        if (channels is not (1 or 2))
            throw new InvalidDataException($"it has {channels} channels; only mono and stereo work");
        if (sampleRate is < 1000 or > 384000)
            throw new InvalidDataException($"its sample rate of {sampleRate} Hz isn't supported");

        var bytes = bits / 8;
        var frames = data.Length / (bytes * channels);
        if (frames == 0)
            throw new InvalidDataException("it has no sound in it");
        if (frames > MaxSeconds * (long)sampleRate)
            throw new InvalidDataException($"it is longer than {MaxSeconds} seconds");

        var output = new float[2 * (int)(frames * (long)IHapticOutput.SampleRate / sampleRate)];
        for (var i = 0; i < output.Length; i++)
        {
            var at = (double)(i / 2) * sampleRate / IHapticOutput.SampleRate;
            var channel = channels == 2 ? i % 2 : 0;
            var frame = (int)at;
            var (from, to) = (Sample(data, frame), Sample(data, Math.Min(frame + 1, frames - 1)));
            output[i] = (float)(from + (at - frame) * (to - from));

            double Sample(ReadOnlySpan<byte> data, int frame)
            {
                var sample = data[((frame * channels + channel) * bytes)..];
                return (encoding, bits) switch
                {
                    (Float, _) => BinaryPrimitives.ReadSingleLittleEndian(sample) is var value && float.IsFinite(value) ? value : 0,
                    (_, 16) => BinaryPrimitives.ReadInt16LittleEndian(sample) / 32768.0,
                    (_, 24) => ((sample[0] << 8 | sample[1] << 16 | sample[2] << 24) >> 8) / 8388608.0,
                    _ => BinaryPrimitives.ReadInt32LittleEndian(sample) / 2147483648.0,
                };
            }
        }
        return output;
    }
}
