using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Knowledge.Tests;

public class BundleValidatorTests
{
    [Fact]
    public void ValidBundleHasNoDiagnostics()
        => BundleValidator.Validate(BundleEntriesJsonTests.Sample()).ShouldBeEmpty();

    [Fact]
    public void ChecksArrayAndCrossKindIds()
    {
        var bundle = BundleEntriesJsonTests.Sample();
        bundle.Examples.Add(new BundleExample { Id = "button-basic" });
        bundle.Enums.Add(new EnumKnowledge { Id = "T:Fixture.Button", Assembly = "Fixture" });

        var diagnostics = BundleValidator.Validate(bundle);
        diagnostics.ShouldContain("bundle: duplicate id 'button-basic' in examples.");
        diagnostics.ShouldContain("bundle: entry id 'T:Fixture.Button' appears in more than one of components, dataTypes, enums.");
    }

    [Fact]
    public void ChecksReferencesAndProductProvenance()
    {
        var bundle = BundleEntriesJsonTests.Sample();
        var component = bundle.Components[1];
        component.Assembly = "Missing.Assembly";
        component.Narrative!.Rules.Add("R-MISSING");
        component.Narrative.References.Add("P:Fixture.Button.Missing");
        bundle.Provenance.Product = "Wrong";

        var diagnostics = BundleValidator.Validate(bundle);
        diagnostics.ShouldContain("bundle: 'assembly' of 'T:Fixture.Button' references missing 'Missing.Assembly'.");
        diagnostics.ShouldContain("bundle: 'rules' of 'T:Fixture.Button' references missing 'R-MISSING'.");
        diagnostics.ShouldContain("bundle: 'references' of 'T:Fixture.Button' references missing 'P:Fixture.Button.Missing'.");
        diagnostics.ShouldContain("bundle: provenance product 'Wrong' does not match product id 'Fixture.Desktop'.");
    }

    [Fact]
    public void ChecksLocalizedTextAndInternalAndExternalTokenVariants()
    {
        var bundle = BundleEntriesJsonTests.Sample();
        bundle.Product.Description.Set("de", "Text");
        bundle.Components[1].ControlTokens!.Tokens[0].Values[0].Variant = "missing";
        bundle.ExternalTokenValues.Add(new ExternalTokenValuesKnowledge
        {
            TokenSet = "T:Fixture.ExternalToken",
            Values = { new TokenValueSetKnowledge { Token = "Color", Values = { new TokenVariantValueKnowledge { Variant = "other" } } } },
        });

        var diagnostics = BundleValidator.Validate(bundle);
        diagnostics.ShouldContain("bundle: language 'de' in product.description is not declared by the product.");
        diagnostics.ShouldContain("bundle: values of 'T:Fixture.ButtonToken/Padding' reference undeclared variant 'missing'.");
        diagnostics.ShouldContain("bundle: values of 'T:Fixture.ExternalToken/Color' reference undeclared variant 'other'.");
    }

    [Fact]
    public void ValidatesSourceVersionsWithoutRepeatingThemInTheBundle()
    {
        var bundle = BundleJsonTests.Sample();
        bundle.Assemblies[0].Version = "6.3.1";
        BundleValidator.Validate(bundle).ShouldBe(["bundle: assembly 'Fixture' version '6.3.1' does not match provenance version '6.3.2'."]);

        bundle.Assemblies[0].Version = bundle.Provenance.Version;
        var read = BundleJsonReader.Read(BundleJsonWriter.Write(bundle));
        read.Assemblies[0].Version.ShouldBeNull();
        BundleValidator.Validate(read).ShouldBeEmpty();
    }
}
