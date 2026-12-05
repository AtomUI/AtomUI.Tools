using System.Text.Json;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Knowledge.Tests;

public sealed class BundleStandaloneTokenTests
{
    [Fact]
    public void StandaloneTokensRemainProductEntries()
    {
        const string input = """
            {"schemaVersion":1,"provenance":{"product":"Fixture","version":"1.0.0","extractor":{},"tool":{}},"product":{"id":"Fixture"},"assemblies":[{"name":"Fixture"}],"standaloneControlTokens":[{"id":"T:Fixture.OrphanToken","assembly":"Fixture","tokens":[{"name":"Size","type":"int","summary":{"en":"The size."},"values":{"light":"4"}}]}],"tokenVariants":[{"id":"light"}]}
            """;
        var bundle = BundleJsonReader.Read(input);
        var json = BundleJsonWriter.Write(bundle);
        using var parsed = JsonDocument.Parse(json);
        var entry = parsed.RootElement.GetProperty("standaloneControlTokens")[0];
        entry.GetProperty("assembly").GetString().ShouldBe("Fixture");
        entry.TryGetProperty("identity", out _).ShouldBeFalse();
        entry.GetProperty("tokens")[0].GetProperty("values").GetProperty("light").GetString().ShouldBe("4");
        BundleValidator.Validate(bundle).ShouldBeEmpty();
        BundleJsonWriter.Write(BundleJsonReader.Read(json)).ShouldBe(json);
    }
}
