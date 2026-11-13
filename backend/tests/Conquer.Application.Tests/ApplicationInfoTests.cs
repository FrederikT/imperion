using Conquer.Engine;

namespace Conquer.Application.Tests;

public class ApplicationInfoTests
{
    [Fact]
    public void RulesModelVersion_MatchesEngine() =>
        Assert.Equal(EngineInfo.RulesModelVersion, ApplicationInfo.RulesModelVersion);
}
