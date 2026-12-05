using Xunit;

namespace AtomUI.Tools.Agent.Docs.Tests;

public sealed class PublishEntryTests
{
    [Theory]
    [InlineData("generate")]
    [InlineData("verify")]
    [InlineData("run")]
    public async Task CommandProvidesHelp(string command)
    {
        using var fixture = new ExtractionFixture();
        var result = await fixture.RunDotnetAsync([typeof(Program).Assembly.Location, command, "--help"],
            TestContext.Current.CancellationToken);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("atomui-agent-docs " + command, result.Output, StringComparison.Ordinal);
    }
}
