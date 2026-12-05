using System.Security.Cryptography;
using System.Text;
using AtomUI.Tools.Agent.Extraction.Tests.Fixtures;
using AtomUI.Tools.Agent.Knowledge;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Extraction.Tests;

public sealed class ExtractionParityTests
{
    [Fact]
    public void CompleteCompilationMatchesFrozenLegacyOutput()
    {
        const string generatedMapping = """
            [assembly: Avalonia.Metadata.XmlnsDefinition("urn:fixture", "Fixture.Generated")]
            namespace Fixture.Generated;
            public sealed class IconStyle : Avalonia.Styling.Style;
            """;
        var manifest = ExtractionHarness.Run(Fixture.Exports.Append(("Fixture/PublicStyles.g.cs", generatedMapping)),
            new KnowledgeOptions { PackageId = "Fixture.Controls", Version = "2.0.0-preview.1" });
        manifest.Xmlns.Single(x => x.Uri == "urn:fixture").ClrNamespaces.ShouldBe(["Fixture.Generated"]);
        manifest.Extractor.Name.ShouldBe("AtomUI.Tools.Agent.Extraction");
        var version = typeof(KnowledgeExtractor).Assembly.GetName().Version!;
        manifest.Extractor.Version.ShouldBe($"{version.Major}.{version.Minor}.{version.Build}");
        // Normalize the provenance of the frozen sample.
        manifest.Extractor.Name = "AtomUI.Tools.Agent.SourceGeneration";
        manifest.Extractor.Version = "1.0.3";
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(KnowledgeJsonWriter.Write(manifest))));
        digest.ShouldBe("A363A790B2327F887FD85D298B9A9CED688F89DEBA69560E8DEC3546542AC7C9");
    }
}
