using AtomUI.Tools.Agent.SourceGeneration.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.SourceGeneration.Tests;

public class AnalyzerTests
{
    private const string Usings = """
        using System;
        using System.ComponentModel;
        using Avalonia;
        using Avalonia.Controls;
        using Avalonia.Controls.Metadata;
        using Avalonia.Interactivity;

        namespace Fixture;

        """;

    private const string ExportsHeader = """
        using AtomUI.Tools.Agent;
        using Fixture;

        """;

    /// <summary>The fixture source (with <see cref="Usings"/>) and its <c>Properties/LLMsExports.cs</c> declarations.</summary>
    private static (string Path, string Source)[] Sources(string source, string exports = "")
        => [(AnalyzerHarness.ExportsPath, ExportsHeader + exports), (AnalyzerHarness.SourcePath, Usings + source)];

    private static void ShouldReportOnce(DiagnosticAnalyzer analyzer, (string Path, string Source)[] sources, string id, string located)
    {
        var diagnostic = AnalyzerHarness.Run(analyzer, sources).ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe(id);
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Warning);
        AnalyzerHarness.LocatedText(diagnostic).ShouldBe(located);
    }

    private static void ShouldReportOnce(DiagnosticAnalyzer analyzer, string source, string exports, string id, string located)
        => ShouldReportOnce(analyzer, Sources(source, exports), id, located);

    private static void ShouldBeClean(DiagnosticAnalyzer analyzer, string source, string exports = "")
        => AnalyzerHarness.Run(analyzer, Sources(source, exports)).ShouldBeEmpty();

    // ATOMUIAGENT001 ---------------------------------------------------------------------------------------------

    private const string ExportCard = "[assembly: LLMsExport(typeof(Card), LLMsCategory.DataDisplay)]";

    [Fact]
    public void Rule001ReportsUndocumentedComponentProperty()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card : Control
            {
                public int Size { get; set; }
            }
            """, ExportCard, "ATOMUIAGENT001", "Size");

    [Fact]
    public void Rule001ReportsUndocumentedComponentEvent()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card : Control
            {
                public event EventHandler? Closed;

                /// <summary>Raises <see cref="Closed"/>.</summary>
                public void Close() => Closed?.Invoke(this, EventArgs.Empty);
            }
            """, ExportCard, "ATOMUIAGENT001", "Closed");

    [Fact]
    public void Rule001ReportsUndocumentedComponentMethod()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card : Control
            {
                public void Refresh()
                {
                }
            }
            """, ExportCard, "ATOMUIAGENT001", "Refresh");

    [Fact]
    public void Rule001ReportsUndocumentedAvaloniaFieldWithoutWrapper()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card : Control
            {
                public static readonly AttachedProperty<bool> PinnedProperty =
                    AvaloniaProperty.RegisterAttached<Card, Control, bool>("Pinned");
            }
            """, ExportCard, "ATOMUIAGENT001", "PinnedProperty");

    [Fact]
    public void Rule001ReportsUndocumentedDataTypeProperty()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), """
            /// <summary>A row.</summary>
            public class Row
            {
                public string Title { get; set; } = "";
            }
            """, "[assembly: LLMsExportDataTypes(typeof(Row))]", "ATOMUIAGENT001", "Title");

    [Fact]
    public void Rule001ReportsUndocumentedPositionalRecordProperty()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), """
            /// <summary>A row.</summary>
            public record Row(string Title);
            """, "[assembly: LLMsExportDataTypes(typeof(Row))]", "ATOMUIAGENT001", "Title");

    [Fact]
    public void Rule001ReportsUndocumentedAutoExportedDataTypeProperty()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), """
            /// <summary>A list.</summary>
            public class FakeList : ItemsControl
            {
            }

            /// <summary>A row contract.</summary>
            public interface IRow
            {
            }

            /// <summary>A row.</summary>
            public class Row : IRow
            {
                public string Title { get; set; } = "";
            }
            """, "[assembly: LLMsExport(typeof(FakeList), LLMsCategory.DataDisplay, ItemData = new[] { typeof(IRow) })]",
            "ATOMUIAGENT001", "Title");

    [Fact]
    public void Rule001ReportsUnresolvedInheritdoc()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card : Control
            {
                /// <inheritdoc/>
                public void Refresh()
                {
                }
            }
            """, ExportCard, "ATOMUIAGENT001", "Refresh");

    private const string InheritsFromAvalonia = """
        /// <summary>A card.</summary>
        public class Card : Control
        {
            /// <inheritdoc cref="Visual.IsVisible"/>
            public bool Shown { get; set; }
        }
        """;

    [Fact]
    public void Rule001AcceptsInheritdocResolvedThroughReferenceDocs()
        => AnalyzerHarness.Run(new AgentDocumentationAnalyzer(), Sources(InheritsFromAvalonia, ExportCard), referenceDocs: """
            <?xml version="1.0"?>
            <doc>
              <members>
                <member name="P:Avalonia.Visual.IsVisible">
                  <summary>Gets or sets a value indicating whether this control is visible.</summary>
                </member>
              </members>
            </doc>
            """).ShouldBeEmpty();

    [Fact]
    public void Rule001ReportsInheritdocIntoUndocumentedReference()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), InheritsFromAvalonia, ExportCard, "ATOMUIAGENT001", "Shown");

    [Fact]
    public void Rule001AcceptsDocumentedExcludedAndSynthesizedMembers()
        => ShouldBeClean(new AgentDocumentationAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card : Control, ICloseable
            {
                public static readonly StyledProperty<int> SizeProperty = AvaloniaProperty.Register<Card, int>(nameof(Size));

                /// <summary>Whether the card is pinned.</summary>
                public static readonly AttachedProperty<bool> PinnedProperty =
                    AvaloniaProperty.RegisterAttached<Card, Control, bool>("Pinned");

                /// <summary>The card size.</summary>
                public int Size
                {
                    get => GetValue(SizeProperty);
                    set => SetValue(SizeProperty, value);
                }

                /// <summary>Raised when closed.</summary>
                public event EventHandler? Closed;

                public int Internal { get; set; }

                /// <inheritdoc/>
                public void Close() => Closed?.Invoke(this, EventArgs.Empty);

                /// <inheritdoc cref="ICloseable.Close"/>
                public void CloseLater()
                {
                }

                /// <summary>Gets <see cref="PinnedProperty"/>.</summary>
                public static bool GetPinned(Control control) => control.GetValue(PinnedProperty);

                /// <summary>Sets <see cref="PinnedProperty"/>.</summary>
                public static void SetPinned(Control control, bool value) => control.SetValue(PinnedProperty, value);

                public override string ToString() => "Card";
            }

            /// <summary>Something that closes.</summary>
            public interface ICloseable
            {
                /// <summary>Closes it.</summary>
                void Close();
            }

            /// <summary>A row.</summary>
            /// <param name="Title">The row title.</param>
            public record Row(string Title);

            /// <summary>Not exported.</summary>
            public class Plain
            {
                public int Value { get; set; }
            }
            """, """
            [assembly: LLMsExport(typeof(Card), LLMsCategory.DataDisplay)]
            [assembly: LLMsExportDataTypes(typeof(Row))]
            [assembly: LLMsExclude(typeof(Card), nameof(Card.Internal))]
            [assembly: LLMsExclude(typeof(Plain))]
            """);

    [Fact]
    public void Rule001ReportsUndocumentedSourceBaseMemberOnce()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), """
            /// <summary>A base.</summary>
            public abstract class CardBase : Control
            {
                public int Size { get; set; }
            }

            /// <summary>A card.</summary>
            public class Card : CardBase
            {
            }

            /// <summary>Another card.</summary>
            public class OtherCard : CardBase
            {
            }
            """, """
            [assembly: LLMsExport(typeof(Card), LLMsCategory.DataDisplay)]
            [assembly: LLMsExport(typeof(OtherCard), LLMsCategory.DataDisplay)]
            """, "ATOMUIAGENT001", "Size");

    [Fact]
    public void Rule001SkipsBaseMemberReservedByExcludedNearerMember()
        => ShouldBeClean(new AgentDocumentationAnalyzer(), """
            /// <summary>A base.</summary>
            public abstract class CardBase : Control
            {
                public int Size { get; set; }
            }

            /// <summary>A card.</summary>
            public class Card : CardBase
            {
                public new int Size { get; set; }
            }
            """, """
            [assembly: LLMsExport(typeof(Card), LLMsCategory.DataDisplay)]
            [assembly: LLMsExclude(typeof(Card), nameof(Card.Size))]
            """);

    [Fact]
    public void Rule001SkipsMembersExcludedOnSourceBaseType()
        => ShouldBeClean(new AgentDocumentationAnalyzer(), """
            /// <summary>A base.</summary>
            public abstract class CardBase : Control
            {
                public int Size { get; set; }
            }

            /// <summary>A card.</summary>
            public class Card : CardBase
            {
            }
            """, """
            [assembly: LLMsExport(typeof(Card), LLMsCategory.DataDisplay)]
            [assembly: LLMsExclude(typeof(CardBase), nameof(CardBase.Size))]
            """);

    [Fact]
    public void Rule001ReportsUndocumentedWrapperlessRoutedEvent()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card : Control
            {
                public static readonly RoutedEvent<RoutedEventArgs> ClosedEvent =
                    RoutedEvent.Register<Card, RoutedEventArgs>("Closed", RoutingStrategies.Bubble);
            }
            """, ExportCard, "ATOMUIAGENT001", "ClosedEvent");

    private const string RegisteredNames = """
        /// <summary>A card.</summary>
        public class Card : Control
        {
            public static readonly RoutedEvent<RoutedEventArgs> OpenedEvent =
                RoutedEvent.Register<Card, RoutedEventArgs>("Shown", RoutingStrategies.Bubble);

            public static readonly StyledProperty<bool> IsPinnedProperty =
                AvaloniaProperty.Register<Card, bool>("Pinned");
        }
        """;

    private const string ExcludeRegisteredNames = """
        [assembly: LLMsExport(typeof(Card), LLMsCategory.DataDisplay)]
        [assembly: LLMsExclude(typeof(Card), "Shown")]
        [assembly: LLMsExclude(typeof(Card), "Pinned")]
        """;

    [Fact]
    public void Rule001SkipsMembersExcludedByRegisteredName()
        => ShouldBeClean(new AgentDocumentationAnalyzer(), RegisteredNames, ExcludeRegisteredNames);

    [Fact]
    public void Rule001AcceptsOverrideInheritingReferenceDocs()
        => AnalyzerHarness.Run(new AgentDocumentationAnalyzer(), ConsistencyKnowledgeTests.ShellSources,
                               referenceDocs: ConsistencyKnowledgeTests.ShellReferenceDocs).ShouldBeEmpty();

    [Fact]
    public void Rule001ReportsOverrideOfUndocumentedExternalMember()
    {
        var diagnostic = AnalyzerHarness.Run(new AgentDocumentationAnalyzer(), ConsistencyKnowledgeTests.ShellSources).ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("ATOMUIAGENT001");
        AnalyzerHarness.LocatedText(diagnostic).ShouldBe("OpenedPopups");
    }

    // ATOMUIAGENT002 ---------------------------------------------------------------------------------------------

    [Fact]
    public void Rule002ReportsUndocumentedPublicEnumMember()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), """
            /// <summary>Sizes.</summary>
            public enum Size
            {
                /// <summary>Small.</summary>
                Small,
                Large,
            }
            """, "", "ATOMUIAGENT002", "Large");

    [Fact]
    public void Rule002AcceptsDocumentedExcludedOrNonPublicEnums()
        => ShouldBeClean(new AgentDocumentationAnalyzer(), """
            /// <summary>Sizes.</summary>
            public enum Size
            {
                /// <summary>Small.</summary>
                Small,
                Large,
            }

            internal enum Hidden
            {
                A,
            }

            /// <summary>Not part of the manifest.</summary>
            public enum Legacy
            {
                A,
            }
            """, """
            [assembly: LLMsExclude(typeof(Legacy))]
            [assembly: LLMsExclude(typeof(Size), nameof(Size.Large))]
            """);

    // ATOMUIAGENT003 ---------------------------------------------------------------------------------------------

    [Fact]
    public void Rule003ReportsUndeclaredPseudoClass()
        => ShouldReportOnce(new AgentPseudoClassAnalyzer(), """
            /// <summary>A card.</summary>
            [PseudoClasses(":open")]
            public class Card : Control
            {
                private const string Closed = ":closed";

                /// <summary>Updates pseudo classes.</summary>
                public void Update(bool open)
                {
                    PseudoClasses.Set(":open", open);
                    PseudoClasses.Set(Closed, !open);
                }
            }
            """, ExportCard, "ATOMUIAGENT003", "Closed");

    [Fact]
    public void Rule003AcceptsDeclaredInheritedAndNonConstantPseudoClasses()
        => ShouldBeClean(new AgentPseudoClassAnalyzer(), """
            /// <summary>A base.</summary>
            [PseudoClasses(":active")]
            public class CardBase : Control
            {
            }

            /// <summary>A card.</summary>
            [PseudoClasses(":open", ":closed")]
            public class Card : CardBase
            {
                /// <summary>Updates pseudo classes.</summary>
                public void Update(bool open, string dynamic)
                {
                    PseudoClasses.Set(":open", open);
                    PseudoClasses.Add(":closed");
                    PseudoClasses.Add(":active");
                    PseudoClasses.Set(dynamic, open);
                    Classes.Add("primary");
                    Classes.Set("compact", open);
                }
            }

            /// <summary>Not a component.</summary>
            public class Other : Control
            {
                /// <summary>Updates pseudo classes.</summary>
                public void Update() => PseudoClasses.Add(":anything");
            }
            """, ExportCard);

    // ATOMUIAGENT004 ---------------------------------------------------------------------------------------------

    [Fact]
    public void Rule004ReportsNonKebabGroup()
        => ShouldReportOnce(new AgentExportDeclarationAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card : Control
            {
            }
            """, """[assembly: LLMsExport(typeof(Card), LLMsCategory.DataDisplay, Group = "DataDisplay")]""",
            "ATOMUIAGENT004", "Group = \"DataDisplay\"");

    [Fact]
    public void Rule004ReportsGroupSpanningCategories()
    {
        var diagnostic = AnalyzerHarness.Run(new AgentExportDeclarationAnalyzer(), Sources("""
            /// <summary>A card.</summary>
            public class Card : Control
            {
            }

            /// <summary>A panel.</summary>
            public class Pane : Control
            {
            }
            """, """
            [assembly: LLMsExport(typeof(Card), LLMsCategory.DataDisplay, Group = "cards")]
            [assembly: LLMsExport(typeof(Pane), LLMsCategory.Layout, Group = "cards")]
            """)).ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("ATOMUIAGENT004");
        AnalyzerHarness.LocatedText(diagnostic).ShouldBe("Group = \"cards\"");
        // The export outside the group's first category (Layout) is reported: Card's line.
        diagnostic.Location.GetLineSpan().StartLinePosition.Line.ShouldBe(2);
    }

    [Fact]
    public void Rule004AcceptsKebabGroupInOneCategory()
        => ShouldBeClean(new AgentExportDeclarationAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card : Control
            {
            }

            /// <summary>A panel.</summary>
            public class Pane : Control
            {
            }
            """, """
            [assembly: LLMsExport(typeof(Card), LLMsCategory.DataDisplay, Group = "cards2")]
            [assembly: LLMsExport(typeof(Pane), LLMsCategory.DataDisplay, Group = "cards2")]
            """);

    // ATOMUIAGENT005 ---------------------------------------------------------------------------------------------

    [Fact]
    public void Rule005ReportsItemsControlWithoutItemData()
        => ShouldReportOnce(new AgentControlExportAnalyzer(), """
            /// <summary>A list.</summary>
            public class FakeList : ItemsControl
            {
            }
            """, "[assembly: LLMsExport(typeof(FakeList), LLMsCategory.DataDisplay)]",
            "ATOMUIAGENT005", "LLMsExport(typeof(FakeList), LLMsCategory.DataDisplay)");

    [Fact]
    public void Rule005AcceptsItemDataOrNonControlKind()
        => ShouldBeClean(new AgentControlExportAnalyzer(), """
            /// <summary>An item.</summary>
            public class FakeItem
            {
            }

            /// <summary>A list.</summary>
            public class FakeList : ItemsControl
            {
            }

            /// <summary>A helper list.</summary>
            public class HelperList : ItemsControl
            {
            }
            """, """
            [assembly: LLMsExport(typeof(FakeList), LLMsCategory.DataDisplay, ItemData = new[] { typeof(FakeItem) })]
            [assembly: LLMsExport(typeof(HelperList), LLMsCategory.DataDisplay, Kind = LLMsExportKind.Helper)]
            """);

    // ATOMUIAGENT006 ---------------------------------------------------------------------------------------------

    [Fact]
    public void Rule006ReportsUnconventionalObsoleteMessage()
        => ShouldReportOnce(new AgentObsoleteAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card
            {
                /// <summary>Old.</summary>
                [Obsolete("Do not use.")]
                public int Old { get; set; }

                /// <summary>Older.</summary>
                [Obsolete("Use Refresh instead.")]
                public void Older()
                {
                }
            }
            """, "", "ATOMUIAGENT006", "Old");

    [Fact]
    public void Rule006ReportsObsoleteWithoutMessage()
        => ShouldReportOnce(new AgentObsoleteAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card
            {
                /// <summary>Older.</summary>
                [Obsolete]
                public void Older()
                {
                }
            }
            """, "", "ATOMUIAGENT006", "Older");

    [Fact]
    public void Rule006AcceptsConventionalObsoleteMessages()
        => ShouldBeClean(new AgentObsoleteAnalyzer(), """
            /// <summary>A card.</summary>
            [Obsolete("Removed in 2.0; use Panel instead.")]
            public class Card
            {
                /// <summary>Old.</summary>
                [Obsolete("Use Card.Refresh instead.")]
                public int Old { get; set; }
            }
            """);

    [Fact]
    public void Rule006IgnoresNonPublicApi()
        => ShouldBeClean(new AgentObsoleteAnalyzer(), """
            internal class Hidden
            {
                [Obsolete("Do not use.")]
                public int Old { get; set; }
            }

            /// <summary>A card.</summary>
            public class Card
            {
                [Obsolete("Do not use.")]
                internal int Old { get; set; }

                [Obsolete]
                private void Older()
                {
                }

                private class Nested
                {
                    [Obsolete]
                    public void Gone()
                    {
                    }
                }
            }
            """);

    // ATOMUIAGENT007 ---------------------------------------------------------------------------------------------

    [Fact]
    public void Rule007ReportsTypeConverterWithoutRemarksExample()
        => ShouldReportOnce(new AgentDocumentationAnalyzer(), """
            /// <summary>A gutter.</summary>
            /// <remarks>Parsed from a string.</remarks>
            [TypeConverter(typeof(GutterConverter))]
            public struct Gutter
            {
            }

            /// <summary>Converts gutters.</summary>
            public class GutterConverter : TypeConverter
            {
            }
            """, "", "ATOMUIAGENT007", "Gutter");

    [Fact]
    public void Rule007AcceptsRemarksExampleOrNonPublicType()
        => ShouldBeClean(new AgentDocumentationAnalyzer(), """
            /// <summary>A gutter.</summary>
            /// <remarks>
            /// Parsed from a string.
            /// <example><c>"8,16"</c> sets horizontal and vertical gutters.</example>
            /// </remarks>
            [TypeConverter(typeof(GutterConverter))]
            public struct Gutter
            {
            }

            [TypeConverter(typeof(GutterConverter))]
            internal struct HiddenGutter
            {
            }

            /// <summary>Converts gutters.</summary>
            public class GutterConverter : TypeConverter
            {
            }
            """);

    // ATOMUIAGENT008 ---------------------------------------------------------------------------------------------

    [Fact]
    public void Rule008ReportsUndeclaredPublicControl()
        => ShouldReportOnce(new AgentControlExportAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card : Control
            {
            }
            """, "", "ATOMUIAGENT008", "Card");

    [Fact]
    public void Rule008AcceptsExportedExcludedAbstractOrNonPublicControls()
        => ShouldBeClean(new AgentControlExportAnalyzer(), """
            /// <summary>A card.</summary>
            public class Card : Control
            {
            }

            /// <summary>Infrastructure.</summary>
            public class Chrome : Control
            {
            }

            /// <summary>A base.</summary>
            public abstract class CardBase : Control
            {
            }

            internal class Hidden : Control
            {
            }

            /// <summary>Not a control.</summary>
            public class Model
            {
            }
            """, """
            [assembly: LLMsExport(typeof(Card), LLMsCategory.DataDisplay)]
            [assembly: LLMsExclude(typeof(Chrome))]
            """);

    [Fact]
    public void Rule008SkipsConventionNamespaces()
        => AnalyzerHarness.Run(new AgentControlExportAnalyzer(), [(AnalyzerHarness.SourcePath, """
            using Avalonia.Controls;

            namespace Fixture.Lib.Primitives
            {
                /// <summary>A thumb.</summary>
                public class Thumb : Control
                {
                }
            }

            namespace Fixture.Lib.Internal.Chrome
            {
                /// <summary>A frame.</summary>
                public class Frame : Control
                {
                }
            }
            """)]).ShouldBeEmpty();

    // ATOMUIAGENT009 ---------------------------------------------------------------------------------------------

    private const string Card = """
        /// <summary>A card.</summary>
        public class Card : Control
        {
        }
        """;

    private const string ExcludeCardFile = ExportsHeader + "[assembly: LLMsExclude(typeof(Card))]";

    [Fact]
    public void Rule009ReportsDeclarationOutsideExportsFile()
        => ShouldReportOnce(new AgentExportDeclarationAnalyzer(),
            [(AnalyzerHarness.SourcePath, Usings + Card), ("Fixture/Properties/AssemblyInfo.cs", ExcludeCardFile)],
            "ATOMUIAGENT009", "LLMsExclude(typeof(Card))");

    [Fact]
    public void Rule009AcceptsDeclarationInExportsFile()
        => AnalyzerHarness.Run(new AgentExportDeclarationAnalyzer(),
            [(AnalyzerHarness.SourcePath, Usings + Card), ("/src/Lib/Properties/LLMsExports.cs", ExcludeCardFile)]).ShouldBeEmpty();

    [Fact]
    public void Rule009AcceptsPlatformPathVariants()
        => AnalyzerHarness.Run(new AgentExportDeclarationAnalyzer(),
            [(AnalyzerHarness.SourcePath, Usings + Card), ("C:\\src\\Lib\\properties\\LLMsExports.CS", ExcludeCardFile)]).ShouldBeEmpty();

    // ATOMUIAGENT010 ---------------------------------------------------------------------------------------------

    [Fact]
    public void Rule010ReportsTargetOutsideAssemblyOrNotPublic()
    {
        var diagnostics = AnalyzerHarness.Run(new AgentExportDeclarationAnalyzer(), Sources("""
            internal class Hidden : Control
            {
            }
            """, """
            [assembly: LLMsExport(typeof(string), LLMsCategory.General)]
            [assembly: LLMsExportDataTypes(typeof(Hidden))]
            """));
        diagnostics.OrderBy(d => d.Location.SourceSpan.Start).Select(d => (d.Id, AnalyzerHarness.LocatedText(d), d.GetMessage(System.Globalization.CultureInfo.InvariantCulture))).ShouldBe(
        [
            ("ATOMUIAGENT010", "LLMsExport(typeof(string), LLMsCategory.General)", "'string' is not a public type declared in this assembly"),
            ("ATOMUIAGENT010", "typeof(Hidden)", "'Fixture.Hidden' is not a public type declared in this assembly"),
        ]);
    }

    [Fact]
    public void Rule010AcceptsPublicTypesOfThisAssembly()
        => ShouldBeClean(new AgentExportDeclarationAnalyzer(), Card + """

            /// <summary>Options.</summary>
            public class Options
            {
            }
            """, """
            [assembly: LLMsExport(typeof(Card), LLMsCategory.General)]
            [assembly: LLMsExportDataTypes(typeof(Options))]
            """);

    // ATOMUIAGENT011 ---------------------------------------------------------------------------------------------

    [Fact]
    public void Rule011ReportsDuplicateExport()
    {
        var diagnostic = AnalyzerHarness.Run(new AgentExportDeclarationAnalyzer(), Sources(Card, """
            [assembly: LLMsExport(typeof(Card), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(Card), LLMsCategory.Navigation)]
            """)).ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("ATOMUIAGENT011");
        AnalyzerHarness.LocatedText(diagnostic).ShouldBe("LLMsExport(typeof(Card), LLMsCategory.Navigation)");
    }

    [Fact]
    public void Rule011ReportsExportedAndExcludedType()
        => ShouldReportOnce(new AgentExportDeclarationAnalyzer(), Card, """
            [assembly: LLMsExport(typeof(Card), LLMsCategory.General)]
            [assembly: LLMsExclude(typeof(Card))]
            """, "ATOMUIAGENT011", "LLMsExclude(typeof(Card))");

    [Fact]
    public void Rule011AcceptsSingleExport()
        => ShouldBeClean(new AgentExportDeclarationAnalyzer(), Card, """
            [assembly: LLMsExport(typeof(Card), LLMsCategory.General)]
            [assembly: LLMsExclude(typeof(Card), nameof(Card.Tag))]
            """);

    // ATOMUIAGENT012 ---------------------------------------------------------------------------------------------

    [Fact]
    public void Rule012ReportsMissingExcludedMember()
        => ShouldReportOnce(new AgentExportDeclarationAnalyzer(), Card, """
            [assembly: LLMsExport(typeof(Card), LLMsCategory.General)]
            [assembly: LLMsExclude(typeof(Card), "Nope")]
            """, "ATOMUIAGENT012", "\"Nope\"");

    [Fact]
    public void Rule012ReportsMissingItemsProperty()
        => ShouldReportOnce(new AgentExportDeclarationAnalyzer(), """
            /// <summary>An item.</summary>
            public class FakeItem
            {
            }

            /// <summary>A list.</summary>
            public class FakeList : ItemsControl
            {
            }
            """, """
            [assembly: LLMsExport(typeof(FakeList), LLMsCategory.DataDisplay, ItemData = new[] { typeof(FakeItem) }, ItemsProperty = "Options")]
            """, "ATOMUIAGENT012", "ItemsProperty = \"Options\"");

    [Fact]
    public void Rule012AcceptsExistingMembersAndRegisteredNames()
        => ShouldBeClean(new AgentExportDeclarationAnalyzer(), RegisteredNames, ExcludeRegisteredNames + """

            [assembly: LLMsExclude(typeof(Card), nameof(Card.OpenedEvent))]
            [assembly: LLMsExclude(typeof(Card), "IsPinned")]
            """);

    // Switch -----------------------------------------------------------------------------------------------------

    public static TheoryData<string> AnalyzerNames => new TheoryData<string>
    {
        nameof(AgentDocumentationAnalyzer),
        nameof(AgentControlExportAnalyzer),
        nameof(AgentPseudoClassAnalyzer),
        nameof(AgentObsoleteAnalyzer),
        nameof(AgentExportDeclarationAnalyzer),
    };

    private static readonly (string Path, string Source)[] ViolatesEveryRule = Sources("""
        [PseudoClasses(":open")]
        public class BadList : ItemsControl
        {
            [Obsolete]
            public int Size { get; set; }

            public void Update() => PseudoClasses.Add(":closed");
        }

        public enum Kind
        {
            A,
        }

        [TypeConverter(typeof(TypeConverter))]
        public class Converted
        {
        }

        public class Unannotated : Control
        {
        }
        """, """
        [assembly: LLMsExport(typeof(BadList), LLMsCategory.DataDisplay, Group = "Bad")]
        [assembly: LLMsExclude(typeof(BadList), "Nope")]
        """);

    private static DiagnosticAnalyzer Create(string name) => name switch
    {
        nameof(AgentDocumentationAnalyzer) => new AgentDocumentationAnalyzer(),
        nameof(AgentControlExportAnalyzer) => new AgentControlExportAnalyzer(),
        nameof(AgentPseudoClassAnalyzer) => new AgentPseudoClassAnalyzer(),
        nameof(AgentExportDeclarationAnalyzer) => new AgentExportDeclarationAnalyzer(),
        _ => new AgentObsoleteAnalyzer(),
    };

    [Theory]
    [MemberData(nameof(AnalyzerNames))]
    public void EnabledAnalyzersReportViolations(string analyzer)
        => AnalyzerHarness.Run(Create(analyzer), ViolatesEveryRule).ShouldNotBeEmpty();

    [Theory]
    [MemberData(nameof(AnalyzerNames))]
    public void DisabledAnalyzersReportNothing(string analyzer)
        => AnalyzerHarness.Run(Create(analyzer), ViolatesEveryRule, enabled: false).ShouldBeEmpty();

    [Fact]
    public void DescriptorsFollowConventions()
    {
        AgentDiagnostics.All.Select(d => d.Id).ShouldBe(Enumerable.Range(1, 12).Select(i => $"ATOMUIAGENT{i:000}"));
        foreach (var descriptor in AgentDiagnostics.All)
        {
            descriptor.Category.ShouldBe("AtomUI.Tools.Agent");
            descriptor.DefaultSeverity.ShouldBe(DiagnosticSeverity.Warning);
            descriptor.IsEnabledByDefault.ShouldBeTrue();
        }
    }

    [Fact]
    public void ExportDeclarationTitlesFollowContract()
        => AgentDiagnostics.All.Where(d => d.Id is "ATOMUIAGENT004" or "ATOMUIAGENT009" or "ATOMUIAGENT010" or "ATOMUIAGENT011" or "ATOMUIAGENT012")
                           .Select(d => d.Title.ToString(System.Globalization.CultureInfo.InvariantCulture))
                           .ShouldBe(
                           [
                               "LLMs export group is not kebab-case or spans categories",
                               "LLMs export declaration outside Properties/LLMsExports.cs",
                               "LLMs export target is not a public type of this assembly",
                               "Type exported more than once or both exported and excluded",
                               "LLMs export references a member that does not exist",
                           ]);
}
