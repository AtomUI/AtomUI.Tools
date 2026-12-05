using System.Text.Json;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Knowledge.Tests;

public class BundleSectionsJsonTests
{
    [Fact]
    public void SectionsMatchSchemaExamplesAndRoundTrip()
    {
        var bundle = BundleJsonTests.Sample();
        var json = BundleJsonWriter.Write(bundle).TrimEnd();
        json = json[..^1] + """
            ,"tokenVariants":[{"id":"arc-light","dimensions":{"language":"Arc"},"featured":true}],
            "externalTokenValues":[{"tokenSet":"T:Fixture.ButtonToken","product":"Fixture.Desktop","productVersion":"6.3.2","values":{"ContentPadding":{"arc-light":"16,6"}}}],
            "externalTypes":[{"id":"T:Fixture.AbstractButton","product":"Fixture.Desktop","productVersion":"6.3.2"}],
            "guides":[{"id":"migration-6.2.0","kind":"migration","version":"6.2.0","source":"docs/migration/6.2.0.md","content":{"cn":"说明","en":"Guide"},"examples":[],"references":["T:Fixture.Button"]}],
            "rules":[{"id":"R-NAMESPACE","level":"must","statement":{"cn":"使用前缀"},"badExample":"<Button/>","goodExample":"<fixture:Button/>","references":["T:Fixture.Button"]}],
            "examples":[{"id":"button-loading","titles":{"cn":"加载"},"files":[{"path":"Button.axaml","language":"axaml","content":"<Button/>"},{"path":"Button.axaml.cs","language":"csharp","content":"class B {}"}]}]}
            """;
        var formatted = BundleJsonWriter.Write(BundleJsonReader.Read(json));
        using var parsed = JsonDocument.Parse(formatted);
        var root = parsed.RootElement;
        Raw(root, "externalTokenValues").ShouldBe("""{"tokenSet":"T:Fixture.ButtonToken","product":"Fixture.Desktop","productVersion":"6.3.2","values":{"ContentPadding":{"arc-light":"16,6"}}}""");
        Raw(root, "externalTypes").ShouldBe("""{"id":"T:Fixture.AbstractButton","product":"Fixture.Desktop","productVersion":"6.3.2"}""");
        Raw(root, "guides").ShouldBe("""{"id":"migration-6.2.0","kind":"migration","version":"6.2.0","source":"docs/migration/6.2.0.md","content":{"cn":"说明","en":"Guide"},"references":["T:Fixture.Button"]}""");
        Raw(root, "rules").ShouldBe("""{"id":"R-NAMESPACE","level":"must","statement":{"cn":"使用前缀"},"badExample":"<Button/>","goodExample":"<fixture:Button/>","references":["T:Fixture.Button"]}""");
        Raw(root, "examples").ShouldBe("""{"id":"button-loading","titles":{"cn":"加载"},"files":[{"path":"Button.axaml","language":"axaml","content":"<Button/>"},{"path":"Button.axaml.cs","language":"csharp","content":"class B {}"}]}""");
        BundleJsonWriter.Write(BundleJsonReader.Read(formatted)).ShouldBe(formatted);
    }

    private static string Raw(JsonElement root, string name) => root.GetProperty(name)[0].GetRawText();
}
