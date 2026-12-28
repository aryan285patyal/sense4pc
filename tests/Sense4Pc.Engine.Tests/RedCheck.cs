namespace Sense4Pc.Engine.Tests;

public sealed class RedCheck
{
    [Fact]
    public void Deliberate_failure_for_issue_33() => Assert.Fail("Expected failure for CI verification.");
}
