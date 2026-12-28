using Sense4Pc.Device;

namespace Sense4Pc.Engine.Tests;

/// <summary>Records the samples the Engine renders. Tests decide when the "audio device" asks for them.</summary>
internal sealed class FakeHapticOutput : IHapticOutput
{
    private HapticSource? _source;

    public List<float> Left { get; } = [];
    public List<float> Right { get; } = [];

    public bool IsAvailable { get; set; } = true;
    public bool Exclusive { get; set; }
    public string Status => "Fake";
    public event Action<string>? StatusChanged { add { } remove { } }

    public void Start(HapticSource source) => _source = source;

    public void Pull(int milliseconds)
    {
        // 48 frames per millisecond, in the small uneven blocks a real device asks for.
        for (var remaining = milliseconds * 48; remaining > 0;)
        {
            var frames = Math.Min(remaining, 100);
            // Dirty on purpose: the source must overwrite everything it is given.
            var block = Enumerable.Repeat(9f, frames * 2).ToArray();
            _source!(block);
            for (var i = 0; i < frames; i++)
            {
                Left.Add(block[2 * i]);
                Right.Add(block[2 * i + 1]);
            }
            remaining -= frames;
        }
    }
}
