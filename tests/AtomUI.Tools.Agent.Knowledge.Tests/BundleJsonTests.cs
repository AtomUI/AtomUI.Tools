using System.Text.Json;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Knowledge.Tests;

public class BundleJsonTests
{
    internal static BundleDocument Sample() => new()
    {
        Provenance = new BundleProvenance
        {
            Standard = 1, ConformanceLevel = "L2", Product = "Fixture.Desktop", Version = "6.3.2",
            Repository = "Fixture/Fixture", SourceCommit = "0123456789abcdef",
            Extractor = new ExtractorKnowledge { Name = "Fixture.Extractor", Version = "1.1.0" },
            Tool = new ExtractorKnowledge { Name = "fixture-agent-docs", Version = "1.1.0" },
            ThemeContract = 1, SinceBase = "6.3.1",
        },
        Product = new BundleProduct
        {
            Id = "Fixture.Desktop", Aliases = { "desktop" }, DisplayName = "Fixture Desktop",
            Description = LocalizedText.Of("cn", "桌面"), DefaultLanguage = "cn",
            Languages = { "cn", "en" }, Visibility = "public", CarrierPackage = "Fixture.Controls",
            Groups = { new BundleGroup { Id = "statistical", Titles = LocalizedText.Of("cn", "统计") } },
            RelatedDocs = { new BundleLink { Title = "Guide", Url = "https://example.com/" } },
        },
        Assemblies = { new BundleAssembly { Name = "Fixture", PackageId = "Fixture.Controls" } },
    };

    [Fact]
    public void ProvenanceAndProductMatchSchemaExample()
    {
        var json = BundleJsonWriter.Write(Sample());
        using var parsed = JsonDocument.Parse(json);
        parsed.RootElement.GetProperty("provenance").EnumerateObject().Select(p => p.Name)
            .ShouldBe(["standard", "conformanceLevel", "product", "version", "repository", "sourceCommit", "extractor", "tool", "themeContract", "sinceBase"]);
        parsed.RootElement.GetProperty("product").EnumerateObject().Select(p => p.Name)
            .ShouldBe(["id", "aliases", "displayName", "description", "defaultLanguage", "languages", "visibility", "carrierPackage", "groups", "relatedDocs"]);
        parsed.RootElement.GetProperty("provenance").GetProperty("version").GetString().ShouldBe("6.3.2");
        parsed.RootElement.GetProperty("product").GetProperty("aliases")[0].GetString().ShouldBe("desktop");
        json.ShouldContain("""{"title":"Guide","url":"https://example.com/"}""");
    }

    [Fact]
    public void EmptyArraysAreOmittedAndOutputIsCompact()
    {
        var json = BundleJsonWriter.Write(Sample());
        json.ShouldStartWith("""{"schemaVersion":1,"provenance":{""");
        json.ShouldEndWith("}\n");
        json.Count(c => c == '\n').ShouldBe(1);
        json.ShouldNotContain("[]");
        json.ShouldNotContain("\"components\"");
        json.ShouldNotContain("\"xmlns\"");
    }

    [Fact]
    public void ReaderRejectsUnknownSchemaVersion()
        => Should.Throw<InvalidOperationException>(() => BundleJsonReader.Read("""{"schemaVersion":2}""")).Message
            .ShouldBe("Unsupported agent bundle schemaVersion '2'.");

    [Fact]
    public void ReaderIgnoresUnknownPropertiesAndRoundTrips()
    {
        var json = BundleJsonWriter.Write(Sample());
        var expanded = json.Replace("\"schemaVersion\":1", "\"schemaVersion\":1,\"optionalFutureData\":{\"a\":true}")
            .Replace("\"id\":\"Fixture.Desktop\"", "\"id\":\"Fixture.Desktop\",\"future\":\"ignored\"");
        BundleJsonWriter.Write(BundleJsonReader.Read(expanded)).ShouldBe(json);
    }
}
