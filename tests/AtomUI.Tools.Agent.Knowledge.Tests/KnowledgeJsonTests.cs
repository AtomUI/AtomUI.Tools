using System.Text.Json;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Knowledge.Tests;

public class KnowledgeJsonTests
{
    private static KnowledgeDocument SampleDocument(string defaultValue = "ButtonIconPlacement.Start", string? summary = null)
    {
        var property = new PropertyKnowledge
        {
            Id = "P:A.B.Prop", Name = "Prop", Kind = "styled", Type = "A.B.Kind", DeclaredBy = "T:A.B",
            Access = "read-write", Inherits = false, Summary = summary,
        };
        property.Defaults.Add(new DefaultValueKnowledge { Source = "register", Value = defaultValue });
        var component = new ComponentKnowledge
        {
            Id = "T:A.B", Name = "B", Kind = "control", Category = "general", Namespace = "A",
        };
        component.Properties.Add(property);
        var doc = new KnowledgeDocument
        {
            Assembly = new AssemblyKnowledge { Name = "A", PackageId = "A", Version = "1.0.0" },
            Extractor = new ExtractorKnowledge { Name = "X", Version = "1.0.0" },
        };
        doc.Components.Add(component);
        var en = new EnumKnowledge { Id = "T:A.E", Name = "E", Namespace = "A", Flags = true };
        en.Members.Add(new EnumMemberKnowledge { Id = "F:A.E.One", Name = "One", Value = 1 });
        doc.Enums.Add(en);
        return doc;
    }

    private static string[] TopLevelNames(string json)
    {
        using var parsed = JsonDocument.Parse(json);
        return parsed.RootElement.EnumerateObject().Select(p => p.Name).ToArray();
    }

    [Fact]
    public void WritesPropertiesInSchemaOrderAndOmitsNulls()
    {
        var json = KnowledgeJsonWriter.Write(SampleDocument());
        json.ShouldStartWith("{\n  \"schemaVersion\": 1,\n  \"standard\": 1,\n  \"assembly\": {");
        TopLevelNames(json).ShouldBe(["schemaVersion", "standard", "assembly", "extractor", "dependencies", "xmlns", "components", "dataTypes", "enums", "globalTokens"]);
        json.ShouldNotContain("null");
        json.ShouldContain("\"inherits\": false");
        json.ShouldContain("\"dependsOn\": []");
        json.ShouldContain("\"value\": 1");
        json.ShouldEndWith("}\n");
        json.ShouldNotContain("\r");
    }

    [Fact]
    public void EscapesQuotesBackslashesAndControlChars()
    {
        var json = KnowledgeJsonWriter.Write(SampleDocument("\"a\\\"b\"\n\t\u0001", "按钮 <ok> & x"));
        using var parsed = JsonDocument.Parse(json);
        parsed.RootElement.GetProperty("components")[0].GetProperty("properties")[0].GetProperty("defaults")[0]
            .GetProperty("value").GetString().ShouldBe("\"a\\\"b\"\n\t\u0001");
        json.ShouldContain("按钮 <ok> & x");
        json.ShouldContain("\\n");
        json.ShouldContain("\\u0001");
    }

    [Fact]
    public void WriterIsDeterministicAndRoundTrips()
    {
        var doc = SampleDocument();
        doc.Components[0].Obsolete = new ObsoleteKnowledge { Message = "m", Replacement = "T:A.C" };
        doc.Components[0].ControlTokens = new ControlTokensKnowledge { Id = "T:A.BToken", Identity = "B", KindType = "T:A.BK" };
        doc.Components[0].ControlTokens!.Tokens.Add(new TokenKnowledge { Name = "Pad", Type = "Thickness" });
        doc.GlobalTokens.Add(new GlobalTokenKnowledge { Name = "G", Layer = "seed", Type = "Color" });
        doc.Components[0].SemanticParts.Add(new SemanticPartKnowledge { Name = "icon", SelectorClass = "semantic-icon", CrossVisualRoot = true });
        doc.Xmlns.Add(new XmlnsKnowledge { Uri = "u", Prefix = "p", ClrNamespaces = { "A" } });
        var a = KnowledgeJsonWriter.Write(doc);
        KnowledgeJsonWriter.Write(doc).ShouldBe(a);
        KnowledgeJsonWriter.Write(KnowledgeJsonReader.Read(a)).ShouldBe(a);
    }

    [Fact]
    public void GroupIsWrittenAfterCategoryOnlyWhenSetAndRoundTrips()
    {
        var doc = SampleDocument();
        KnowledgeJsonWriter.Write(doc).ShouldNotContain("\"group\"");
        doc.Components[0].Group = "statistical";
        var json = KnowledgeJsonWriter.Write(doc);
        using var parsed = JsonDocument.Parse(json);
        var names = parsed.RootElement.GetProperty("components")[0].EnumerateObject().Select(p => p.Name).ToArray();
        names.Take(6).ShouldBe(["id", "name", "kind", "category", "group", "namespace"]);
        var read = KnowledgeJsonReader.Read(json);
        read.Components[0].Group.ShouldBe("statistical");
        KnowledgeJsonWriter.Write(read).ShouldBe(json);
    }

    [Fact]
    public void ReaderRejectsUnknownSchemaVersion()
        => Should.Throw<InvalidOperationException>(() => KnowledgeJsonReader.Read("{\"schemaVersion\": 2}")).Message.ShouldBe("Unsupported agent knowledge schemaVersion '2'.");

    [Fact]
    public void AbstractTemplateRoundTripsAndOmitsEmptyChildren()
    {
        var doc = SampleDocument();
        doc.Components[0].AbstractTemplate = new AbstractTemplateKnowledge
        {
            Theme = "ButtonTheme",
            Root = new TemplateNodeKnowledge
            {
                Type = "Border",
                Children = { new TemplateNodeKnowledge { Type = "ContentPresenter", Name = "PART_Content", Stability = "internal-observable" } },
            },
        };
        var json = KnowledgeJsonWriter.Write(doc);
        using var parsed = JsonDocument.Parse(json);
        var template = parsed.RootElement.GetProperty("components")[0].GetProperty("abstractTemplate");
        template.GetProperty("theme").GetString().ShouldBe("ButtonTheme");
        var child = template.GetProperty("root").GetProperty("children")[0];
        child.GetProperty("name").GetString().ShouldBe("PART_Content");
        child.TryGetProperty("children", out _).ShouldBeFalse();
        child.TryGetProperty("truncated", out _).ShouldBeFalse();
        KnowledgeJsonWriter.Write(KnowledgeJsonReader.Read(json)).ShouldBe(json);
    }

    [Fact]
    public void ControlTokenSetIdIsWrittenBeforeIdentity()
    {
        var doc = SampleDocument();
        doc.Components[0].ControlTokens = new ControlTokensKnowledge { Id = "T:A.BToken", Identity = "B", KindType = "T:A.BK" };
        using var parsed = JsonDocument.Parse(KnowledgeJsonWriter.Write(doc));
        var set = parsed.RootElement.GetProperty("components")[0].GetProperty("controlTokens");
        set.EnumerateObject().Select(p => p.Name).ShouldBe(["id", "identity", "kindType", "tokens"]);
        set.GetProperty("id").GetString().ShouldBe("T:A.BToken");
    }

    [Fact]
    public void KnowledgeWriterOmitsBundleOnlyFields()
    {
        var doc = SampleDocument();
        var component = doc.Components[0];
        component.Assembly = "A";
        component.Summary = "Source";
        component.LocalizedSummary = LocalizedText.Of("cn", "译文");
        component.Since = "1.0.0";
        component.Narrative = new ComponentNarrativeKnowledge { Source = "docs/a.md" };
        var token = new TokenKnowledge { Name = "Padding", Type = "Thickness", Values = { new TokenVariantValueKnowledge { Variant = "dark", Value = "4" } } };
        component.ControlTokens = new ControlTokensKnowledge { Id = "T:A.BToken", Tokens = { token } };

        using var parsed = JsonDocument.Parse(KnowledgeJsonWriter.Write(doc));
        var result = parsed.RootElement.GetProperty("components")[0];
        result.GetProperty("summary").GetString().ShouldBe("Source");
        result.TryGetProperty("assembly", out _).ShouldBeFalse();
        result.TryGetProperty("since", out _).ShouldBeFalse();
        result.TryGetProperty("narrative", out _).ShouldBeFalse();
        result.GetProperty("controlTokens").GetProperty("tokens")[0].TryGetProperty("values", out _).ShouldBeFalse();
        parsed.RootElement.TryGetProperty("tokenAlgorithms", out _).ShouldBeFalse();
    }
}
