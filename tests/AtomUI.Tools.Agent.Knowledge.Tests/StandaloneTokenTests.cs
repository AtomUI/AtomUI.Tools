using System.Text.Json;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Knowledge.Tests;

public sealed class StandaloneTokenTests
{
    [Fact]
    public void IndependentTokenSetsRoundTripWithoutInventingComponentOrKindType()
    {
        const string input = """
            {"schemaVersion":1,"standaloneControlTokens":[{"id":"T:Fixture.ZToken","tokens":[{"name":"Spacing","type":"int"}]},{"id":"T:Fixture.AToken","kindType":"T:Fixture.Choices","tokens":[]}]}
            """;
        var document = KnowledgeJsonReader.Read(input);
        var json = KnowledgeJsonWriter.Write(document);
        using var parsed = JsonDocument.Parse(json);
        var sets = parsed.RootElement.GetProperty("standaloneControlTokens").EnumerateArray().ToArray();
        sets.Select(x => x.GetProperty("id").GetString()).ShouldBe(["T:Fixture.AToken", "T:Fixture.ZToken"]);
        sets[1].TryGetProperty("identity", out _).ShouldBeFalse();
        sets[1].TryGetProperty("kindType", out _).ShouldBeFalse();
        parsed.RootElement.GetProperty("components").GetArrayLength().ShouldBe(0);
        KnowledgeJsonWriter.Write(KnowledgeJsonReader.Read(json)).ShouldBe(json);
    }

    [Fact]
    public void EmptyStandaloneTokenSetListPreservesExistingManifestShape()
        => KnowledgeJsonWriter.Write(new KnowledgeDocument()).ShouldNotContain("standaloneControlTokens");
}
