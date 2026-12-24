using System.Buffers.Binary;

namespace Sense4Pc.App.Prototype;

/// <summary>PROTOTYPE. Just enough WAV reading (16-bit PCM) to draw a real file; the real reader is WavFile on issue-5-profiles.</summary>
internal static class Sounds
{
    private const int Buckets = 1500;

    public static FakeSound Read(string path)
    {
        if (new FileInfo(path).Length > 64 * 1024 * 1024)
            throw new InvalidDataException("the file is too large");
        var file = File.ReadAllBytes(path);
        if (file.Length < 12 || !file.AsSpan(0, 4).SequenceEqual("RIFF"u8) || !file.AsSpan(8, 4).SequenceEqual("WAVE"u8))
            throw new InvalidDataException("not a WAV file. Only WAV works for now.");
        int channels = 0, rate = 0, bits = 0, from = 0, length = 0;
        for (var at = 12L; at + 8 <= file.Length;)
        {
            var size = Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan((int)at + 4)), (uint)(file.Length - at - 8));
            var body = (int)at + 8;
            if (file.AsSpan((int)at, 4).SequenceEqual("fmt "u8) && size >= 16)
                (channels, rate, bits) = (BitConverter.ToUInt16(file, body + 2), BitConverter.ToInt32(file, body + 4), BitConverter.ToUInt16(file, body + 14));
            else if (file.AsSpan((int)at, 4).SequenceEqual("data"u8))
                (from, length) = (body, (int)size);
            at = body + size + size % 2;
        }
        if (bits != 16 || channels is not (1 or 2) || rate <= 0)
            throw new InvalidDataException("this prototype only reads 16-bit mono or stereo WAV files");
        var frames = length / 2 / channels;
        if (frames == 0)
            throw new InvalidDataException("it has no sound in it");

        float[] Peaks(int channel)
        {
            var peaks = new float[Buckets];
            for (var i = 0; i < frames; i++)
            {
                ref var peak = ref peaks[(long)i * Buckets / frames];
                peak = Math.Max(peak, Math.Abs(BitConverter.ToInt16(file, from + (i * channels + channel) * 2) / 32768f));
            }
            return peaks;
        }
        var left = Peaks(0);
        return new FakeSound(Path.GetFileName(path), left, channels == 2 ? Peaks(1) : left, frames * 1000.0 / rate);
    }

    /// <summary>A made-up stereo blast: loud left, echo on the right.</summary>
    public static FakeSound Boom()
    {
        var random = new Random(7);
        float[] left = new float[Buckets], right = new float[Buckets];
        for (var i = 0; i < Buckets; i++)
        {
            var t = i / (double)Buckets * 2.4 - .15;
            double Blast(double at, double size, double fade) => t < at ? 0 : size * Math.Exp(-(t - at) / fade);
            left[i] = (float)Math.Min(1, (Blast(0, 1, .28) + Blast(.9, .3, .2)) * (.6 + .4 * random.NextDouble()) + .01);
            right[i] = (float)Math.Min(1, (Blast(.05, .6, .3) + Blast(.9, .5, .25)) * (.6 + .4 * random.NextDouble()) + .01);
        }
        return new FakeSound("shotgun-blast.wav", left, right, 2400);
    }
}
