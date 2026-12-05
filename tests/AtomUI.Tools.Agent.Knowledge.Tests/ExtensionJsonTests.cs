using System.Globalization;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Knowledge.Tests;

public class ExtensionJsonTests
{
    internal const string Example = """
        {
          "schemaVersion": 1,
          "extensionDescriptors": [{
            "namespace": "fixture.charts", "scope": "component",
            "titles": {"cn":"扩展","en":"Extensions"},
            "fields": [
              {"name":"seriesKinds","type":"string[]","titles":{"en":"Series kinds"}},
              {"name":"defaultSeries","type":"id","titles":{"en":"Default series"}},
              {"name":"threshold","type":"number","titles":{"en":"Threshold"}},
              {"name":"stacked","type":"boolean","titles":{"en":"Stacked"}},
              {"name":"limits","type":"number[]","titles":{"en":"Limits"}}
            ]
          }],
          "components": [{
            "id":"T:Fixture.Chart",
            "extensions":{"fixture.charts":{"seriesKinds":["line","bar"],"defaultSeries":"T:Fixture.LineSeries","threshold":1.5,"stacked":true,"limits":[]}}
          }]
        }
        """;

    [Fact]
    public void ExtensionsAreOmittedWhenEmpty()
        => KnowledgeJsonWriter.Write(new KnowledgeDocument()).ShouldNotContain("\"extension");

    [Fact]
    public void DescriptorsAndValuesRoundTrip()
    {
        var document = KnowledgeJsonReader.Read(Example);
        document.Components.Single().Extensions.Single().Fields.Select(f => f.Type)
            .ShouldBe(["string[]", "id", "number", "boolean", "number[]"]);
        var json = KnowledgeJsonWriter.Write(document);
        json.ShouldContain("\"seriesKinds\": [");
        json.ShouldContain("\"defaultSeries\": \"T:Fixture.LineSeries\"");
        KnowledgeJsonWriter.Write(KnowledgeJsonReader.Read(json)).ShouldBe(json);
    }

    [Fact]
    public void ExtensionValuesUseJsonTypesAndInvariantCulture()
    {
        var prior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            using var parsed = JsonDocument.Parse(KnowledgeJsonWriter.Write(KnowledgeJsonReader.Read(Example)));
            var fields = parsed.RootElement.GetProperty("components")[0].GetProperty("extensions").GetProperty("fixture.charts");
            fields.GetProperty("threshold").GetRawText().ShouldBe("1.5");
            fields.GetProperty("stacked").GetBoolean().ShouldBeTrue();
        }
        finally
        {
            CultureInfo.CurrentCulture = prior;
        }
    }

    [Fact]
    public void InfersUndescribedScalarAndArrayTypes()
    {
        var doc = KnowledgeJsonReader.Read("""{"schemaVersion":1,"extensions":{"fixture":{"limit":1e-7,"active":false,"sizes":[1,2],"names":[]}}}""");
        doc.Extensions.Single().Fields.Select(f => f.Type).ShouldBe(["number", "boolean", "number[]", "string[]"]);
        KnowledgeJsonWriter.Write(doc).ShouldContain("1e-7");
    }
}
