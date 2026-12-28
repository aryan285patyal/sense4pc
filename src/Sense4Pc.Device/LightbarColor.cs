namespace Sense4Pc.Device;

/// <summary>RGB intensity for the DualSense light bar. Zero on all channels turns it off.</summary>
public readonly record struct LightbarColor(byte Red, byte Green, byte Blue);
