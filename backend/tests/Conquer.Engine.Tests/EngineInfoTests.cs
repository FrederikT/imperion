namespace Conquer.Engine.Tests;

public class EngineInfoTests
{
    [Fact]
    public void RulesModelVersion_IsPositive() => Assert.True(EngineInfo.RulesModelVersion > 0);
}
