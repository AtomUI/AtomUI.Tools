using System.Xml.Linq;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.SourceGeneration.Tests;

/// <summary>
/// Locks the ReferenceDocs contract of the buildTransitive targets. MSBuild targets have no compiled unit to call,
/// so these tests read the targets XML; the AdditionalFiles a real build produces are confirmed by product build logs.
/// </summary>
public class BuildIntegrationTests
{
    private const string ReferenceDocsTargetName = "AtomUIAgentKnowledgeAddReferenceDocs";
    private const string PrefixesProperty = "_AtomUIAgentKnowledgeReferenceDocPrefixes";
    private const string DependsOnProperty = "_AtomUIAgentKnowledgeReferenceDocsDependsOn";

    [Fact]
    public void ReferenceDocsTargetUsesDependencyPrefixes()
    {
        var target = LoadReferenceDocsTarget();

        var referenceDoc = SingleInclude(target, "_AtomUIAgentKnowledgeReferenceDoc");
        var condition = (string?)referenceDoc.Attribute("Condition") ?? string.Empty;
        condition.ShouldNotContain("StartsWith('Avalonia')");
        condition.ShouldContain("StartsWith('%(AtomUIAgentKnowledgePrefix)')");
        ((string?)referenceDoc.Attribute("Include")).ShouldBe("@(_AtomUIAgentKnowledgeReferenceDocCandidate)");

        // Each candidate pairs one reference doc with one prefix taken from $(_AtomUIAgentKnowledgeReferenceDocPrefixes).
        ((string?)SingleInclude(target, "_AtomUIAgentKnowledgeReferenceDocPrefix").Attribute("Include")).ShouldBe("$(_AtomUIAgentKnowledgeReferenceDocPrefixes)");
        var candidate = SingleInclude(target, "_AtomUIAgentKnowledgeReferenceDocCandidate");
        ((string?)candidate.Attribute("Include")).ShouldBe("@(ReferencePath->'%(RootDir)%(Directory)%(Filename).xml')");
        ((string?)candidate.Attribute("AtomUIAgentKnowledgePrefix")).ShouldBe("%(_AtomUIAgentKnowledgeReferenceDocPrefix.Identity)");

        // A reference matching several prefixes passes the filter once per match; only existing docs reach the
        // generator, marked ReferenceDocs.
        var additionalFiles = SingleInclude(target, "AdditionalFiles");
        ((string?)additionalFiles.Attribute("Include")).ShouldBe("@(_AtomUIAgentKnowledgeReferenceDoc->Distinct())");
        ((string?)additionalFiles.Attribute("Condition")).ShouldBe("Exists('%(FullPath)')");
        ((string?)additionalFiles.Attribute("AtomUIAgentKnowledgeKind")).ShouldBe("ReferenceDocs");
    }

    [Fact]
    public void ReferenceDocsPrefixesDefaultToAtomUIAndAvalonia()
    {
        var definitions = LoadReferenceDocsTarget()
                          .Descendants()
                          .Where(element => element.Name.LocalName == PrefixesProperty)
                          .Select(element => (Condition: RemoveWhitespace((string?)element.Attribute("Condition")), Value: element.Value.Trim()))
                          .ToArray();

        definitions.ShouldBe(new[]
        {
            ("'$(AtomUIAgentKnowledgeDependencyPrefixes)'==''", "AtomUI.;Avalonia"),
            ("'$(AtomUIAgentKnowledgeDependencyPrefixes)'!=''", "$(AtomUIAgentKnowledgeDependencyPrefixes);Avalonia"),
        }, ignoreOrder: true);
    }

    [Fact]
    public void ReferenceDocsRunAfterAvaloniaPrivateApiReferences()
    {
        // With AvaloniaAccessUnstablePrivateApis the Avalonia package removes its ref assemblies after
        // ResolveTargetingPackAssets and adds the lib assemblies back to ReferencePath only before CoreCompile, so the
        // reference docs must be collected after AddReferencePathsToRealAvaloniaAssemblies.
        var target = LoadReferenceDocsTarget();
        ((string?)target.Attribute("DependsOnTargets") ?? string.Empty).ShouldContain($"$({DependsOnProperty})");

        var definitions = LoadTargetsRoot()
                          .Descendants()
                          .Where(element => element.Name.LocalName == DependsOnProperty)
                          .Select(element => (Condition: RemoveWhitespace((string?)element.Attribute("Condition")).ToLowerInvariant(),
                              Value: element.Value.Trim()))
                          .ToArray();

        definitions.ShouldNotBeEmpty();
        var enabled = definitions.Where(d => d.Condition.Contains("'$(avaloniaaccessunstableprivateapis)'") && d.Condition.Contains("'true'")
                                             && !d.Condition.Contains("!=")).ToArray();
        enabled.ShouldHaveSingleItem().Value.ShouldContain("AddReferencePathsToRealAvaloniaAssemblies");
        // MSBuild compares condition strings case-insensitively, so 'True' also matches; any other value leaves it empty.
        definitions.Except(enabled).ShouldAllBe(d => d.Value.Length == 0);
    }

    private static XElement SingleInclude(XElement target, string itemType)
        => target.Descendants()
                 .Where(element => element.Name.LocalName == itemType && element.Attribute("Include") is not null)
                 .ShouldHaveSingleItem($"{itemType} Include element");

    private static string RemoveWhitespace(string? value)
        => value is null ? string.Empty : string.Concat(value.Where(c => !char.IsWhiteSpace(c)));

    private static XElement LoadTargetsRoot()
        => XDocument.Load(FindTargetsFile()).Root
           ?? throw new InvalidOperationException("The buildTransitive targets file has no root element.");

    private static XElement LoadReferenceDocsTarget()
    {
        return LoadTargetsRoot().Elements()
                   .Where(element => element.Name.LocalName == "Target" && (string?)element.Attribute("Name") == ReferenceDocsTargetName)
                   .ShouldHaveSingleItem($"{ReferenceDocsTargetName} target");
    }

    private static string FindTargetsFile()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "AtomUI.Tools.slnx")))
            {
                return Path.Combine(current.FullName, "src", "AtomUI.Tools.Agent.SourceGeneration", "buildTransitive",
                    "AtomUI.Tools.Agent.SourceGeneration.targets");
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Unable to locate AtomUI.Tools repository root.");
    }
}
