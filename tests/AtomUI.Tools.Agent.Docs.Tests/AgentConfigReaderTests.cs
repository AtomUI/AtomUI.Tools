using AtomUI.Tools.Agent.Docs.Extract;
using AtomUI.Tools.Agent.Docs.Input;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Docs.Tests;

public sealed class AgentConfigReaderTests
{
    [Theory]
    [InlineData("\"standard\":1", "\"standard\":2", "standard is 1")]
    [InlineData("\"aliases\":[\"second\"]", "\"aliases\":[\"first\"]", "duplicate alias")]
    [InlineData("\"Fixture.Second\"", "\"Fixture.First\"", "assigned more than once")]
    [InlineData("\"ruleSeverity\":{}", "\"ruleSeverity\":{\"ATOMUIAGENT001\":\"mute\"}", "Invalid severity")]
    public void RejectsInvalidRepositoryConfig(string oldValue, string newValue, string message)
    {
        using var fixture = new ExtractionFixture();
        fixture.WriteConfig();
        var json = File.ReadAllText(fixture.Config);
        json.ShouldContain(oldValue);
        File.WriteAllText(fixture.Config, json.Replace(oldValue, newValue, StringComparison.Ordinal));
        Should.Throw<InvalidDataException>(() => AgentConfigReader.Read(fixture.Root)).Message.ShouldContain(message);
    }

    [Fact]
    public void ParsesExplicitSelectionAndDefaultWorkDirectory()
    {
        using var fixture = new ExtractionFixture();
        var standard = ExtractCommand.Parse([fixture.Root]);
        standard.WorkDirectory.ShouldBe(Path.Combine(fixture.Root, ".agent-docs"));
        var explicitInputs = ExtractCommand.Parse([fixture.Root, "--target-framework", "net10.0", "--project", "First/First.csproj", "--work-dir", ".local"]);
        explicitInputs.Framework.ShouldBe("net10.0");
        explicitInputs.Projects.ShouldBe([fixture.First]);
        explicitInputs.WorkDirectory.ShouldBe(Path.Combine(fixture.Root, ".local"));
        Should.Throw<ArgumentException>(() => ExtractCommand.Parse([fixture.Root, "--work-dir"]));
    }
}
