using System.Text.Json;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Knowledge.Tests;

public class BundleEntriesJsonTests
{
    internal static BundleDocument Sample()
    {
        var bundle = BundleJsonTests.Sample();
        bundle.TokenVariants.Add(new TokenVariantKnowledge { Id = "dark" });
        var button = new ComponentKnowledge
        {
            Id = "T:Fixture.Button", Name = "Button", Assembly = "Fixture", Since = "6.0.0",
            Summary = "Performs an action.", Obsolete = new ObsoleteKnowledge { Message = "Use B instead." },
            Properties = { new PropertyKnowledge { Id = "P:Fixture.Button.IsLoading", Summary = "Indicates loading." } },
            ControlTokens = new ControlTokensKnowledge
            {
                Id = "T:Fixture.ButtonToken",
                Tokens = { new TokenKnowledge { Name = "Padding", Values = { new TokenVariantValueKnowledge { Variant = "dark", Value = "4" } } } },
            },
            Narrative = new ComponentNarrativeKnowledge
            {
                Source = "docs/button.md", Usage = LocalizedText.Of("cn", "- 操作"),
                Alternatives = { new AlternativeKnowledge { Component = "T:Fixture.Other", When = LocalizedText.Of("cn", "导航") } },
                Examples = { "button-basic" }, Rules = { "R-BUTTON" }, References = { "P:Fixture.Button.IsLoading" },
            },
        };
        bundle.Components.Add(new ComponentKnowledge { Id = "T:Fixture.Other", Assembly = "Fixture", NarrativeOf = button.Id });
        bundle.Components.Add(button);
        bundle.Examples.Add(new BundleExample { Id = "button-basic" });
        bundle.Rules.Add(new BundleRule { Id = "R-BUTTON" });
        return bundle;
    }

    [Fact]
    public void EntriesRoundTripAndSortWithoutMutatingInput()
    {
        var bundle = Sample();
        var json = BundleJsonWriter.Write(bundle);
        using var parsed = JsonDocument.Parse(json);
        parsed.RootElement.GetProperty("components").EnumerateArray().Select(c => c.GetProperty("id").GetString())
            .ShouldBe(["T:Fixture.Button", "T:Fixture.Other"]);
        bundle.Components.Select(c => c.Id).ShouldBe(["T:Fixture.Other", "T:Fixture.Button"]);
        BundleJsonWriter.Write(BundleJsonReader.Read(json)).ShouldBe(json);
    }

    [Fact]
    public void NarrativeAndMemberFieldsUseTheirSchemaRepresentations()
    {
        var json = BundleJsonWriter.Write(Sample());
        using var parsed = JsonDocument.Parse(json);
        var components = parsed.RootElement.GetProperty("components");
        var button = components[0];
        var names = button.EnumerateObject().Select(p => p.Name).ToList();
        names.Take(2).ShouldBe(["id", "assembly"]);
        names.IndexOf("since").ShouldBe(names.IndexOf("obsolete") - 1);
        button.GetProperty("summary").GetProperty("en").GetString().ShouldBe("Performs an action.");
        button.GetProperty("properties")[0].GetProperty("summary").GetProperty("en").GetString().ShouldBe("Indicates loading.");
        button.GetProperty("controlTokens").GetProperty("tokens")[0].GetProperty("values").GetProperty("dark").GetString().ShouldBe("4");
        button.GetProperty("narrative").GetProperty("alternatives")[0].GetProperty("when").GetProperty("cn").GetString().ShouldBe("导航");
        components[1].GetProperty("narrativeOf").GetString().ShouldBe("T:Fixture.Button");
        components[1].TryGetProperty("narrative", out _).ShouldBeFalse();
    }

    [Fact]
    public void FactsOnlyComponentKeepsTheOriginalEnglishSummaryAlongsideTheTranslation()
    {
        var bundle = Sample();
        bundle.Provenance.ConformanceLevel = "L1";
        var button = bundle.Components[1];
        button.Narrative = null;
        button.LocalizedSummary = LocalizedText.Of("cn", "触发操作。");

        var result = BundleJsonReader.Read(BundleJsonWriter.Write(bundle)).Components[0];
        result.LocalizedSummary!.Select(translation => translation.Key).ShouldBe(["cn", "en"]);
        result.Summary.ShouldBe("Performs an action.");
    }

    [Fact]
    public void OtherEntryKindsAndMembersRoundTrip()
    {
        var bundle = Sample();
        var component = bundle.Components[1];
        component.Events.Add(new EventKnowledge { Id = "E:Fixture.Button.Click", Since = "6.0.1", Summary = "Click event" });
        component.Methods.Add(new MethodKnowledge { Id = "M:Fixture.Button.Invoke", Since = "6.0.2", Summary = "Invokes the button." });
        component.SemanticParts.Add(new SemanticPartKnowledge
        {
            Name = "icon", StyleType = "T:Fixture.ButtonIconStyle", Since = "6.0.3", LocalizedSummary = LocalizedText.Of("en", "The icon."),
        });
        bundle.DataTypes.Add(new DataTypeKnowledge { Id = "T:Fixture.Item", Assembly = "Fixture", Since = "6.0.4" });
        bundle.Enums.Add(new EnumKnowledge
        {
            Id = "T:Fixture.Mode", Assembly = "Fixture", Since = "6.0.5",
            Members = { new EnumMemberKnowledge { Id = "F:Fixture.Mode.Zero", Value = 0, Since = "6.0.6" } },
        });
        bundle.GlobalTokens.Add(new GlobalTokenKnowledge
        {
            Name = "ColorPrimary", Assembly = "Fixture", Layer = "seed", Since = "6.0.7",
            Values = { new TokenVariantValueKnowledge { Variant = "dark", Value = "#000000" } },
        });

        var json = BundleJsonWriter.Write(bundle);
        var read = BundleJsonReader.Read(json);
        read.Components[0].Events.Single().Since.ShouldBe("6.0.1");
        read.Components[0].Methods.Single().Since.ShouldBe("6.0.2");
        read.Components[0].SemanticParts.Single().Since.ShouldBe("6.0.3");
        read.DataTypes.Single().Since.ShouldBe("6.0.4");
        read.Enums.Single().Since.ShouldBe("6.0.5");
        read.Enums.Single().Members.Single().Since.ShouldBe("6.0.6");
        read.GlobalTokens.Single().Since.ShouldBe("6.0.7");
        read.GlobalTokens.Single().Values.Single().Value.ShouldBe("#000000");
        BundleJsonWriter.Write(read).ShouldBe(json);
    }
}
