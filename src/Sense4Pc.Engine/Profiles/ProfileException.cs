namespace Sense4Pc.Engine;

/// <summary>A mistake in a Profile that the JSON Schema can't express. The message completes "<c>place: …</c>".</summary>
internal sealed class ProfileException(string message) : Exception(message);
