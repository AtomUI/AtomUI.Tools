using Xunit;

namespace AtomUI.Tools.Agent.Docs.Tests;

public sealed class TokensEntryTests
{
    [Fact]
    public async Task TokenCommandsAreAvailableInTheTool()
    {
        using var fixture = new ExtractionFixture();
        var result = await fixture.RunDotnetAsync([typeof(Program).Assembly.Location, "tokens", "--help"],
            TestContext.Current.CancellationToken);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("tokens capture", result.Output, StringComparison.Ordinal);
    }
}
