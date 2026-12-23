namespace Sense4Pc.Engine.Tests;

internal sealed class TemporaryDirectory : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("sense4pc-tests-").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
