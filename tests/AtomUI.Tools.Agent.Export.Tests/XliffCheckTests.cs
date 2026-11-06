using AtomUI.Tools.Agent.Export.I18n;
using AtomUI.Tools.Agent.Knowledge;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Export.Tests;

public sealed class XliffCheckTests
{
    // One component with an own property and a property inherited from Avalonia, and one enum whose second member has
    // no summary.
    private const string ManifestJson = """
        {
          "schemaVersion": 1,
          "assembly": { "name": "AtomUI.Desktop.Controls", "packageId": "AtomUI.Desktop.Controls", "version": "6.2.10" },
          "extractor": { "name": "AtomUI.Tools.Agent.SourceGeneration", "version": "1.0.1" },
          "components": [
            {
              "id": "T:AtomUI.Desktop.Controls.Button",
              "name": "Button",
              "kind": "control",
              "category": "general",
              "namespace": "AtomUI.Desktop.Controls",
              "summary": "A button triggers an immediate operation.",
              "properties": [
                {
                  "id": "P:AtomUI.Desktop.Controls.Button.IsLoading",
                  "name": "IsLoading",
                  "kind": "styled",
                  "type": "System.Boolean",
                  "declaredBy": "T:AtomUI.Desktop.Controls.Button",
                  "access": "read-write",
                  "summary": "Whether the button shows a loading indicator."
                },
                {
                  "id": "P:Avalonia.Controls.ContentControl.Content",
                  "name": "Content",
                  "kind": "styled",
                  "type": "System.Object",
                  "declaredBy": "T:Avalonia.Controls.ContentControl@12.1.4",
                  "access": "read-write",
                  "summary": "Gets or sets the content to display."
                }
              ]
            }
          ],
          "enums": [
            {
              "id": "T:AtomUI.Desktop.Controls.ButtonType",
              "name": "ButtonType",
              "namespace": "AtomUI.Desktop.Controls",
              "flags": false,
              "summary": "The visual type of a button.",
              "members": [
                { "id": "F:AtomUI.Desktop.Controls.ButtonType.Primary", "name": "Primary", "value": 0, "summary": "The primary action button." },
                { "id": "F:AtomUI.Desktop.Controls.ButtonType.Default", "name": "Default", "value": 1 }
              ]
            }
          ]
        }
        """;

    private static readonly XliffUnit ButtonUnit =
        new XliffUnit("T:AtomUI.Desktop.Controls.Button", "A button triggers an immediate operation.", "按钮用于触发一个即时操作。");

    private static readonly XliffUnit IsLoadingUnit =
        new XliffUnit("P:AtomUI.Desktop.Controls.Button.IsLoading", "Whether the button shows a loading indicator.", "是否显示加载状态。");

    private static readonly XliffUnit ButtonTypeUnit =
        new XliffUnit("T:AtomUI.Desktop.Controls.ButtonType", "The visual type of a button.", "按钮的视觉类型。");

    private static readonly XliffUnit PrimaryUnit =
        new XliffUnit("F:AtomUI.Desktop.Controls.ButtonType.Primary", "The primary action button.", "主按钮。");

    private static KnowledgeDocument ReadManifest() => KnowledgeJsonReader.Read(ManifestJson);

    private static XliffDocument Translations(params XliffUnit[] units)
    {
        var document = new XliffDocument { Culture = "zh-CN" };
        foreach (var unit in units)
        {
            document.SetUnit(unit);
        }

        return document;
    }

    [Fact]
    public void ReportsStaleWhenSourceDiffers()
    {
        var outdated = new XliffUnit("P:AtomUI.Desktop.Controls.Button.IsLoading", "Whether the button is loading.", "是否加载中。");

        var result = XliffCheck.Run(Translations(ButtonUnit, outdated, ButtonTypeUnit, PrimaryUnit), ReadManifest());

        result.Stale.ToArray().ShouldBe(["P:AtomUI.Desktop.Controls.Button.IsLoading"]);
        result.Missing.ShouldBeEmpty();
    }

    [Fact]
    public void ReportsMissingOwnMemberWithSummary()
    {
        var result = XliffCheck.Run(Translations(), ReadManifest());

        // Types, own properties and enum members with a summary, sorted by ordinal ID.
        result.Missing.ToArray().ShouldBe([
            "F:AtomUI.Desktop.Controls.ButtonType.Primary",
            "P:AtomUI.Desktop.Controls.Button.IsLoading",
            "T:AtomUI.Desktop.Controls.Button",
            "T:AtomUI.Desktop.Controls.ButtonType",
        ]);
        result.Stale.ShouldBeEmpty();
    }

    [Fact]
    public void IgnoresInheritedExternalMembers()
    {
        // Content is declared by T:Avalonia.Controls.ContentControl@12.1.4: it is neither demanded nor compared.
        var externalUnit = new XliffUnit("P:Avalonia.Controls.ContentControl.Content", "An outdated source.", "内容。");

        var result = XliffCheck.Run(Translations(ButtonUnit, IsLoadingUnit, ButtonTypeUnit, PrimaryUnit, externalUnit), ReadManifest());

        result.Missing.ShouldBeEmpty();
        result.Stale.ShouldBeEmpty();
    }

    [Fact]
    public void IgnoresExternalEnums()
    {
        // An enum from another assembly carries an @<version> suffix: neither it nor its members are expected.
        var json = ManifestJson.Replace("\"enums\": [", """
            "enums": [
                {
                  "id": "T:Avalonia.Controls.PlacementMode@12.1.4",
                  "name": "PlacementMode",
                  "namespace": "Avalonia.Controls",
                  "flags": false,
                  "summary": "Defines how a popup is placed.",
                  "members": [
                    { "id": "F:Avalonia.Controls.PlacementMode.Bottom@12.1.4", "name": "Bottom", "value": 0, "summary": "Below the target." }
                  ]
                },
            """, StringComparison.Ordinal);

        var result = XliffCheck.Run(Translations(), KnowledgeJsonReader.Read(json));

        result.Missing.ToArray().ShouldBe([
            "F:AtomUI.Desktop.Controls.ButtonType.Primary",
            "P:AtomUI.Desktop.Controls.Button.IsLoading",
            "T:AtomUI.Desktop.Controls.Button",
            "T:AtomUI.Desktop.Controls.ButtonType",
        ]);
    }

    [Fact]
    public void IgnoresMembersWithoutSummary()
    {
        // ButtonType.Default has no summary in the fixture, and IsLoading loses its summary here.
        var manifest = ReadManifest();
        manifest.Components[0].Properties[0].Summary = null;

        var result = XliffCheck.Run(Translations(ButtonUnit, ButtonTypeUnit, PrimaryUnit), manifest);

        result.Missing.ShouldBeEmpty();
        result.Stale.ShouldBeEmpty();
    }
}
