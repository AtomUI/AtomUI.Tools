using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.SourceGeneration.Tests;

/// <summary>
/// Cross-cutting extractor invariants: source-file order independence, <c>LLMsExclude</c> on enums and name reservation,
/// documentation inherited by overrides, and tooling dependencies.
/// </summary>
public class ConsistencyKnowledgeTests
{
    private const string ReferenceDocsPath = "/ref/Avalonia.Controls.xml";

    private static readonly Dictionary<string, string> EnabledOptions = new Dictionary<string, string>
    {
        ["build_property.AtomUIAgentKnowledge"] = "true",
    };

    private static GeneratorRunResult RunGenerator(IEnumerable<(string Path, string Source)> sources, string? referenceDocs = null)
    {
        AdditionalText[]? files = null;
        Dictionary<string, IDictionary<string, string>>? options = null;
        if (referenceDocs is not null)
        {
            files = new AdditionalText[] { new InMemoryAdditionalText(ReferenceDocsPath, referenceDocs) };
            options = new Dictionary<string, IDictionary<string, string>>
            {
                [ReferenceDocsPath] = new Dictionary<string, string> { ["build_metadata.AdditionalFiles.AtomUIAgentKnowledgeKind"] = "ReferenceDocs" },
            };
        }

        return GeneratorHarness.Run(new DefaultAgentKnowledgeGenerator(), sources, EnabledOptions, files, options);
    }

    private static KnowledgeDocument Run(IEnumerable<(string Path, string Source)> sources, string? referenceDocs = null)
        => GeneratorHarness.ReadKnowledge(RunGenerator(sources, referenceDocs))!;

    private static string Json(IEnumerable<(string Path, string Source)> sources)
        => RunGenerator(sources).GeneratedSources.Single().SourceText.ToString();

    // I1: file-order independence ---------------------------------------------------------------------------------

    /// <summary>One part of <c>SplitList</c>; it also carries the declaration file for both parts.</summary>
    private static readonly (string Path, string Source)[] SplitA =
    {
        ("Properties/LLMsExports.cs", """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(SplitList), LLMsCategory.DataDisplay, ItemData = new[] { typeof(ZetaItem), typeof(AlphaItem) })]
            """),
        ("Fixture/SplitA.cs", """
            using Avalonia.Controls;
            using Avalonia.Controls.Metadata;

            namespace Fixture;

            /// <summary>An item.</summary>
            public class ZetaItem
            {
            }

            public static class PseudoA
            {
                /// <summary>Open (zeta wording).</summary>
                public const string Open = ":open";
            }

            /// <summary>A split list.</summary>
            [TemplatePart("PART_Host", typeof(Panel))]
            [PseudoClasses(PseudoA.Open)]
            public partial class SplitList : ItemsControl
            {
            }
            """),
    };

    private static readonly (string Path, string Source)[] SplitB =
    {
        ("Fixture/SplitB.cs", """
            using Avalonia.Controls;
            using Avalonia.Controls.Metadata;

            namespace Fixture;

            /// <summary>An item.</summary>
            public class AlphaItem
            {
            }

            public static class PseudoB
            {
                /// <summary>Open (alpha wording).</summary>
                public const string Open = ":open";
            }

            [TemplatePart("PART_Host", typeof(Border))]
            [PseudoClasses(PseudoB.Open)]
            public partial class SplitList
            {
            }
            """),
    };

    [Fact]
    public void PartialComponentAttributesAreFileOrderIndependent()
    {
        Json(SplitA.Concat(SplitB)).ShouldBe(Json(SplitB.Concat(SplitA)));

        var list = Run(SplitA.Concat(SplitB)).Components.Single(c => c.Name == "SplitList");
        list.ItemData.Select(d => d.DataType).ShouldBe(["T:Fixture.AlphaItem", "T:Fixture.ZetaItem"]);
        list.TemplateParts.Single(t => t.Name == "PART_Host").Type.ShouldStartWith("T:Avalonia.Controls.Border@");
        list.PseudoClasses.Single(p => p.Name == ":open").Summary.ShouldBe("Open (alpha wording).");
    }

    // I2: LLMsExclude on enums -----------------------------------------------------------------------------------------

    private static readonly (string Path, string Source)[] IgnoredEnums =
    {
        ("Properties/LLMsExports.cs", """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(FakeSwitch), LLMsCategory.DataEntry)]

            // 排除
            [assembly: LLMsExclude(typeof(FakeInternalMode))]
            [assembly: LLMsExclude(typeof(FakeMode), nameof(FakeMode.Legacy))]
            """),
        ("Fixture/IgnoredEnums.cs", """
            using Avalonia;
            using Avalonia.Controls;

            namespace Fixture;

            /// <summary>Modes.</summary>
            public enum FakeMode
            {
                /// <summary>On.</summary>
                On,

                Legacy,

                /// <summary>Off.</summary>
                Off,
            }

            public enum FakeInternalMode
            {
                A,
            }

            /// <summary>A switch.</summary>
            public class FakeSwitch : Control
            {
                /// <summary>The mode.</summary>
                public FakeMode Mode { get; set; }

                /// <summary>The internal mode.</summary>
                public FakeInternalMode InternalMode { get; set; }
            }
            """),
    };

    [Fact]
    public void IgnoredEnumMembersAreSkipped()
        => Run(IgnoredEnums).Enums.Single(e => e.Name == "FakeMode").Members.Select(m => m.Name).ShouldBe(["On", "Off"]);

    [Fact]
    public void IgnoredEnumTypesAreExcluded()
        => Run(IgnoredEnums).Enums.ShouldNotContain(e => e.Name == "FakeInternalMode");

    // Shared rule: an ignored nearer member reserves its name ------------------------------------------------------

    private static readonly (string Path, string Source)[] Reserved =
    {
        ("Properties/LLMsExports.cs", """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(ReservedChild), LLMsCategory.Other)]

            // 排除
            [assembly: LLMsExclude(typeof(ReservedChild), nameof(ReservedChild.Changed))]
            [assembly: LLMsExclude(typeof(ReservedChild), nameof(ReservedChild.Closed))]
            [assembly: LLMsExclude(typeof(ReservedChild), nameof(ReservedChild.Plain))]
            [assembly: LLMsExclude(typeof(ReservedChild), nameof(ReservedChild.SizeProperty))]
            """),
        ("Fixture/Reserved.cs", """
            using System;
            using Avalonia;
            using Avalonia.Controls;
            using Avalonia.Interactivity;

            namespace Fixture;

            /// <summary>A base.</summary>
            public class ReservedBase : Control
            {
                /// <summary>The size.</summary>
                public static readonly StyledProperty<int> SizeProperty = AvaloniaProperty.Register<ReservedBase, int>(nameof(Size));

                /// <summary>The size.</summary>
                public int Size
                {
                    get => GetValue(SizeProperty);
                    set => SetValue(SizeProperty, value);
                }

                /// <summary>A plain value.</summary>
                public int Plain { get; set; }

                /// <summary>Raised when closed.</summary>
                public static readonly RoutedEvent<RoutedEventArgs> ClosedEvent =
                    RoutedEvent.Register<ReservedBase, RoutedEventArgs>(nameof(Closed), RoutingStrategies.Bubble);

                /// <summary>Raised when closed.</summary>
                public event EventHandler<RoutedEventArgs>? Closed
                {
                    add => AddHandler(ClosedEvent, value);
                    remove => RemoveHandler(ClosedEvent, value);
                }

                /// <summary>Raised when changed.</summary>
                public event EventHandler? Changed;

                /// <summary>Raises Changed.</summary>
                public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
            }

            /// <summary>A derived component that hides base members from the manifest.</summary>
            public class ReservedChild : ReservedBase
            {
                public static new readonly StyledProperty<int> SizeProperty = ReservedBase.SizeProperty.AddOwner<ReservedChild>();

                public new int Plain { get; set; }

                public new event EventHandler<RoutedEventArgs>? Closed
                {
                    add => AddHandler(ClosedEvent, value);
                    remove => RemoveHandler(ClosedEvent, value);
                }

                public new event EventHandler? Changed;

                /// <summary>Raises Changed.</summary>
                public void RaiseChildChanged() => Changed?.Invoke(this, EventArgs.Empty);
            }
            """),
    };

    [Fact]
    public void IgnoredNearerPropertyReservesItsName()
    {
        var child = Run(Reserved).Components.Single(c => c.Name == "ReservedChild");
        child.Properties.ShouldNotContain(p => p.Name == "Size");
        child.Properties.ShouldNotContain(p => p.Name == "Plain");
    }

    [Fact]
    public void IgnoredNearerEventReservesItsName()
    {
        var child = Run(Reserved).Components.Single(c => c.Name == "ReservedChild");
        child.Events.ShouldNotContain(e => e.Name == "Closed");
        child.Events.ShouldNotContain(e => e.Name == "Changed");
    }

    // I3: overrides inherit the overridden member's documentation ---------------------------------------------------

    internal const string ShellSource = """
        using System.Collections.Generic;
        using Avalonia.Controls;
        using Avalonia.Controls.Primitives;

        namespace Fixture;

        /// <summary>A shell.</summary>
        public class Shell : TopLevel
        {
            /// <summary>Creates a shell.</summary>
            public Shell()
                : base(null!)
            {
            }

            public override IReadOnlyList<Popup> OpenedPopups => base.OpenedPopups;
        }
        """;

    internal const string ShellReferenceDocs = """
        <?xml version="1.0"?>
        <doc>
          <members>
            <member name="P:Avalonia.Controls.TopLevel.OpenedPopups">
              <summary>Gets the popups opened by this top level.</summary>
            </member>
          </members>
        </doc>
        """;

    /// <summary>The declaration for <see cref="ShellSource"/>, shared with the documentation analyzer tests.</summary>
    internal const string ShellExports = """
        using AtomUI.Tools.Agent;
        using Fixture;

        // 组件
        [assembly: LLMsExport(typeof(Shell), LLMsCategory.Layout)]
        """;

    internal static readonly (string Path, string Source)[] ShellSources =
        [("Properties/LLMsExports.cs", ShellExports), ("Fixture/Shell.cs", ShellSource)];

    [Fact]
    public void OverrideWithoutDocsInheritsReferenceSummary()
        => Run(ShellSources, ShellReferenceDocs)
           .Components.Single(c => c.Name == "Shell")
           .Properties.Single(p => p.Name == "OpenedPopups")
           .Summary.ShouldBe("Gets the popups opened by this top level.");

    // Tooling dependencies -------------------------------------------------------------------------------------------

    [Fact]
    public void EveryAgentToolingAssemblyIsExcludedFromDependencies()
    {
        var facts = Run([("Fixture/Empty.cs", "namespace Fixture;")]);
        facts.Dependencies.ShouldNotContain(d => d.PackageId.StartsWith("AtomUI.Tools.Agent.", StringComparison.Ordinal));
    }
}
