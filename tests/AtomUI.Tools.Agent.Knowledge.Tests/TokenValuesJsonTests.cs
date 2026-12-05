using System.Text.Json;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Knowledge.Tests;

public class TokenValuesJsonTests
{
    internal const string Snapshot = """
        {
          "contractVersion": 1,
          "variants": [
            {"id":"design-light","dimensions":{"language":"Design","appearance":"Light","density":"Default"},"featured":true},
            {"id":"design-dark","dimensions":{"language":"Design","appearance":"Dark","density":"Default"},"featured":true},
            {"id":"design-light-compact","dimensions":{"language":"Design","appearance":"Light","density":"Compact"},"featured":false}
          ],
          "globalTokens": {"ColorPrimary":{"design-light":"#FF1677FF","design-dark":"#FF1668DC","design-light-compact":"#FF1677FF"}},
          "controlTokens": {"T:Fixture.ButtonToken":{"ContentPadding":{"design-light-compact":"7,0","design-light":"15,4","design-dark":"15,4"}}}
        }
        """;

    [Fact]
    public void ContractExampleRoundTrips()
    {
        var json = TokenValuesJson.Write(TokenValuesJson.Read(Snapshot));
        using var parsed = JsonDocument.Parse(json);
        var padding = parsed.RootElement.GetProperty("controlTokens").GetProperty("T:Fixture.ButtonToken").GetProperty("ContentPadding");
        padding.EnumerateObject().Select(p => p.Name).ShouldBe(["design-light", "design-dark", "design-light-compact"]);
        padding.GetProperty("design-light-compact").GetString().ShouldBe("7,0");
        TokenValuesJson.Write(TokenValuesJson.Read(json)).ShouldBe(json);
    }

    [Fact]
    public void ValidatorAcceptsContractExample()
        => TokenValuesValidator.Validate(TokenValuesJson.Read(Snapshot)).ShouldBeEmpty();

    [Theory]
    [InlineData("""{"contractVersion":2,"variants":[{"id":"light"}]}""", "token-values: unsupported contractVersion '2'.")]
    [InlineData("""{"contractVersion":1,"variants":[]}""", "token-values: variants is empty.")]
    [InlineData("""{"contractVersion":1,"variants":[{"id":"light"},{"id":"light"}]}""", "token-values: duplicate variant id 'light'.")]
    [InlineData("""{"contractVersion":1,"variants":[{"id":"Light--Mode"}]}""", "token-values: variant id 'Light--Mode' is not kebab-case.")]
    [InlineData("""{"contractVersion":1,"variants":[{"id":"light"}],"globalTokens":{"G":{"dark":"x"}}}""", "token-values: value of 'G' references undeclared variant 'dark'.")]
    [InlineData("""{"contractVersion":1,"variants":[{"id":"light"}],"controlTokens":{"T:X":{"Pad":{"dark":"4"}}}}""", "token-values: value of 'T:X/Pad' references undeclared variant 'dark'.")]
    public void ValidatorReportsMalformedSnapshot(string json, string error)
        => TokenValuesValidator.Validate(TokenValuesJson.Read(json)).ShouldBe([error]);
}
