namespace AtomUI.Tools.Agent.SourceGeneration.Tests.Fixtures;

/// <summary>Fixtures for the assembly-level LLMs export declarations (<c>Properties/LLMsExports.cs</c>).</summary>
internal static partial class Fixture
{
    public const string ExportsPath = "Fixture/Properties/LLMsExports.cs";

    private const string ExportTypes = """
        namespace Fixture;

        public class FakeButton : Avalonia.Controls.Button
        {
            public string? Legacy { get; set; }
        }

        public class FakeDerivedButton : FakeButton
        {
        }

        public class FakeTabs : Avalonia.Controls.ItemsControl
        {
        }

        public class FakeTabItem : Avalonia.Controls.ContentControl
        {
        }

        public class FakePie : Avalonia.Controls.Control
        {
        }

        public class FakeInternalPanel : Avalonia.Controls.Panel
        {
        }

        public interface IFakeTabData
        {
            string? Header { get; }
        }

        public class FakeTabData : IFakeTabData
        {
            public string? Header { get; set; }
        }

        public abstract class FakeTabDataBase : IFakeTabData
        {
            public string? Header { get; set; }
        }

        internal class HiddenTabData : IFakeTabData
        {
            public string? Header { get; set; }
        }

        public class FakeOptions
        {
        }
        """;

    public static readonly (string Path, string Source)[] Exports =
    {
        (ExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(FakeTabs), LLMsCategory.Navigation, ItemData = new[] { typeof(IFakeTabData) })]
            [assembly: LLMsExport(typeof(FakeTabItem), LLMsCategory.Navigation, Kind = LLMsExportKind.Item)]
            [assembly: LLMsExport(typeof(FakePie), LLMsCategory.Visualization, Group = "statistical")]

            // 数据类型
            [assembly: LLMsExportDataTypes(typeof(FakeOptions))]

            // 排除
            [assembly: LLMsExclude(typeof(FakeInternalPanel))]
            [assembly: LLMsExclude(typeof(FakeButton), nameof(FakeButton.Legacy))]
            """),
        ("Fixture/Controls.cs", ExportTypes),
    };

    public static readonly (string Path, string Source)[] OpenGenericExport =
    {
        (ExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            [assembly: LLMsExport(typeof(FakeSource<>), LLMsCategory.DataDisplay)]
            """),
        ("Fixture/FakeSource.cs", """
            namespace Fixture;

            public class FakeSource<T> : Avalonia.Controls.Control
            {
            }
            """),
    };

    /// <summary>The same type exported twice; <paramref name="generalFirst"/> swaps the declaration order.</summary>
    public static (string Path, string Source)[] DuplicateExport(bool generalFirst)
    {
        const string General = "[assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General)]";
        const string Navigation = "[assembly: LLMsExport(typeof(FakeButton), LLMsCategory.Navigation, Group = \"menus\")]";
        return new[]
        {
            (ExportsPath, "using AtomUI.Tools.Agent;\nusing Fixture;\n\n"
                          + (generalFirst ? General + "\n" + Navigation : Navigation + "\n" + General) + "\n"),
            ("Fixture/Controls.cs", ExportTypes),
        };
    }

    /// <summary>The same type exported twice in one category, differing only in kind; <paramref name="itemFirst"/> swaps the order.</summary>
    public static (string Path, string Source)[] DuplicateKinds(bool itemFirst)
    {
        const string Item = "[assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General, Kind = LLMsExportKind.Item)]";
        const string Helper = "[assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General, Kind = LLMsExportKind.Helper)]";
        return new[]
        {
            (ExportsPath, "using AtomUI.Tools.Agent;\nusing Fixture;\n\n"
                          + (itemFirst ? Item + "\n" + Helper : Helper + "\n" + Item) + "\n"),
            ("Fixture/Controls.cs", ExportTypes),
        };
    }

    /// <summary>A non-kebab group used in two categories, and empty or blank groups.</summary>
    public static readonly (string Path, string Source)[] GroupProblems =
    {
        (ExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            [assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General, Group = "Bad_Group")]
            [assembly: LLMsExport(typeof(FakePie), LLMsCategory.Visualization, Group = "Bad_Group")]
            [assembly: LLMsExport(typeof(FakeTabs), LLMsCategory.Navigation, Group = "", ItemData = new[] { typeof(IFakeTabData) })]
            [assembly: LLMsExport(typeof(FakeTabItem), LLMsCategory.Navigation, Group = " ", Kind = LLMsExportKind.Item)]
            """),
        ("Fixture/Controls.cs", ExportTypes),
    };

    /// <summary>One export per <c>LLMsCategory</c> member, type <c>C{n}</c> for the member with value n.</summary>
    public static (string Path, string Source)[] AllCategories(IReadOnlyList<string> members)
    {
        var declarations = string.Join("\n", members.Select((m, i) => $"[assembly: LLMsExport(typeof(C{i}), LLMsCategory.{m})]"));
        var types = string.Join("\n", members.Select((_, i) => $"public class C{i} : Avalonia.Controls.Control {{ }}"));
        return new[]
        {
            (ExportsPath, "using AtomUI.Tools.Agent;\nusing Fixture;\n\n" + declarations + "\n"),
            ("Fixture/Categories.cs", "namespace Fixture;\n\n" + types + "\n"),
        };
    }

    public static readonly (string Path, string Source)[] InvalidExports =
    {
        (ExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            [assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General, Group = "Bad_Group")]
            [assembly: LLMsExport(typeof(FakeTabs), LLMsCategory.Navigation, Group = "shared", ItemData = new[] { typeof(IFakeTabData) }, ItemsProperty = "Missing")]
            [assembly: LLMsExport(typeof(FakePie), LLMsCategory.Visualization, Group = "shared")]
            [assembly: LLMsExport(typeof(string), LLMsCategory.Other)]
            [assembly: LLMsExport(typeof(HiddenControl), LLMsCategory.Other)]
            [assembly: LLMsExport(typeof(FakeInternalPanel), LLMsCategory.Layout)]

            [assembly: LLMsExportDataTypes(typeof(FakeOptions), typeof(HiddenTabData))]

            [assembly: LLMsExclude(typeof(FakeInternalPanel))]
            [assembly: LLMsExclude(typeof(FakeButton), "Nope")]
            [assembly: LLMsExclude(typeof(FakeButton), "Legacy")]
            """),
        ("Fixture/Elsewhere.cs", """
            using AtomUI.Tools.Agent;
            using Fixture;

            [assembly: LLMsExport(typeof(FakeTabItem), LLMsCategory.Navigation, Kind = LLMsExportKind.Item)]

            namespace Fixture
            {
                internal class HiddenControl : Avalonia.Controls.Control
                {
                }
            }
            """),
        ("Fixture/Controls.cs", ExportTypes),
    };

    /// <summary>Exclusions matched by logical name: Avalonia property and routed event fields, CLR members, enum members.</summary>
    /// <summary>Exclusions by registered name: a routed event registered as "Shown" without CLR wrapper, a property as "Pinned".</summary>
    public static readonly (string Path, string Source)[] RegisteredNameExclusions =
    {
        (ExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            [assembly: LLMsExport(typeof(FakeDialog), LLMsCategory.Feedback)]
            [assembly: LLMsExclude(typeof(FakeDialog), "Shown")]
            [assembly: LLMsExclude(typeof(FakeDialog), "Pinned")]
            """),
        ("Fixture/FakeDialog.cs", """
            using Avalonia;
            using Avalonia.Interactivity;

            namespace Fixture;

            /// <summary>A dialog.</summary>
            public class FakeDialog : Avalonia.Controls.Control
            {
                /// <summary>Raised when shown.</summary>
                public static readonly RoutedEvent<RoutedEventArgs> OpenedEvent =
                    RoutedEvent.Register<FakeDialog, RoutedEventArgs>("Shown", RoutingStrategies.Bubble);

                /// <summary>Raised when closed.</summary>
                public static readonly RoutedEvent<RoutedEventArgs> ClosedEvent =
                    RoutedEvent.Register<FakeDialog, RoutedEventArgs>("Closed", RoutingStrategies.Bubble);

                /// <summary>Whether pinned.</summary>
                public static readonly StyledProperty<bool> IsPinnedProperty =
                    AvaloniaProperty.Register<FakeDialog, bool>("Pinned");
            }
            """),
    };

    public static readonly (string Path, string Source)[] MemberExclusions =
    {
        (ExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            [assembly: LLMsExport(typeof(FakeField), LLMsCategory.General)]
            [assembly: LLMsExclude(typeof(FakeField), "IsCompact")]
            [assembly: LLMsExclude(typeof(FakeField), "ClickedEvent")]
            [assembly: LLMsExclude(typeof(FakeField), "Run")]
            [assembly: LLMsExclude(typeof(FakeField), "Changed")]
            [assembly: LLMsExclude(typeof(FakeField), "IsEnabled")]
            [assembly: LLMsExclude(typeof(FakeMode), "Legacy")]
            """),
        ("Fixture/FakeField.cs", """
            using Avalonia;
            using Avalonia.Interactivity;

            namespace Fixture;

            public class FakeField : Avalonia.Controls.Control
            {
                public static readonly StyledProperty<bool> IsCompactProperty =
                    AvaloniaProperty.Register<FakeField, bool>(nameof(IsCompact));

                public static readonly RoutedEvent<RoutedEventArgs> ClickedEvent =
                    RoutedEvent.Register<FakeField, RoutedEventArgs>(nameof(Clicked), RoutingStrategies.Bubble);

                public event System.EventHandler? Changed;

                public event System.EventHandler<RoutedEventArgs>? Clicked;

                public void Run() { }

                internal bool IsCompact { get; set; }
            }

            public enum FakeMode
            {
                Normal,
                Legacy,
            }
            """),
    };

    public static readonly (string Path, string Source)[] NullArrays =
    {
        (ExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            [assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General, ItemData = null)]
            [assembly: LLMsExportDataTypes(null)]
            [assembly: LLMsExportDataTypes(typeof(FakeOptions))]
            """),
        ("Fixture/Controls.cs", ExportTypes),
    };

    /// <summary>A component implementing an item data type, also declared explicitly as a data type.</summary>
    public static readonly (string Path, string Source)[] ComponentAsDataType =
    {
        (ExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            [assembly: LLMsExport(typeof(FakeTabs), LLMsCategory.Navigation, ItemData = new[] { typeof(IFakeTabData) })]
            [assembly: LLMsExport(typeof(FakeDataTab), LLMsCategory.Navigation, Kind = LLMsExportKind.Item)]
            [assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General)]
            [assembly: LLMsExportDataTypes(typeof(FakeButton), typeof(FakeOptions))]
            """),
        ("Fixture/FakeDataTab.cs", """
            namespace Fixture;

            public class FakeDataTab : Avalonia.Controls.ContentControl, IFakeTabData
            {
                public string? Header { get; set; }
            }
            """),
        ("Fixture/Controls.cs", ExportTypes),
    };

    /// <summary>The declaration file path used by the knowledge fixtures.</summary>
    public const string KnowledgeExportsPath = "Properties/LLMsExports.cs";

    /// <summary>Knowledge produced from declarations: categories, groups, member and data type exclusions, unexported controls.</summary>
    public static readonly (string Path, string Source)[] Exclusions =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(FakeDerivedButton), LLMsCategory.General, Group = "buttons")]
            [assembly: LLMsExport(typeof(FakeTabs), LLMsCategory.Navigation, ItemData = new[] { typeof(IFakeTabData) })]
            [assembly: LLMsExport(typeof(FakeTabItem), LLMsCategory.Navigation, Kind = LLMsExportKind.Item)]
            [assembly: LLMsExport(typeof(FakeSelect), LLMsCategory.DataEntry, Group = "pickers")]

            // 排除
            [assembly: LLMsExclude(typeof(FakeButton), "IsUsedInCompactSpace")]
            [assembly: LLMsExclude(typeof(FakeTabData))]
            """),
        ("Fixture/Controls.cs", """
            using Avalonia;
            using Avalonia.Controls;

            namespace Fixture;

            public class FakeButton : Button
            {
                public static readonly StyledProperty<bool> IsUsedInCompactSpaceProperty =
                    AvaloniaProperty.Register<FakeButton, bool>("IsUsedInCompactSpace");

                public static readonly StyledProperty<bool> IsCompactProperty =
                    AvaloniaProperty.Register<FakeButton, bool>("IsCompact");
            }

            public class FakeDerivedButton : FakeButton
            {
            }

            public class FakeUnexported : Control
            {
            }

            public class FakeTabs : ItemsControl
            {
            }

            public class FakeTabItem : ContentControl
            {
            }

            public class FakeSelect : Control
            {
            }

            public interface IFakeTabData
            {
                string? Header { get; }
            }

            public class FakeTabData : IFakeTabData
            {
                public string? Header { get; set; }
            }

            public class FakeOtherTabData : IFakeTabData
            {
                public string? Header { get; set; }
            }
            """),
    };

    /// <summary>The referenced assembly of <see cref="CrossAssembly"/>, compiled separately as <c>Other</c>.</summary>
    public static readonly (string Path, string Source)[] OtherAssembly =
    {
        ("Other/IOtherOption.cs", """
            namespace Other;

            public interface IOtherOption
            {
                string? Label { get; }
            }
            """),
    };

    /// <summary>Item data declared with an interface of a referenced assembly (<see cref="OtherAssembly"/>).</summary>
    public static readonly (string Path, string Source)[] CrossAssembly =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(FakeSelect), LLMsCategory.DataEntry, ItemData = new[] { typeof(Other.IOtherOption) }, ItemsProperty = nameof(FakeSelect.OptionsSource))]
            """),
        ("Fixture/FakeSelect.cs", """
            using System.Collections.Generic;
            using Other;

            namespace Fixture;

            public class FakeSelect : Avalonia.Controls.Control
            {
                public IEnumerable<IOtherOption>? OptionsSource { get; set; }
            }

            public class FakeOption : IOtherOption
            {
                public string? Label { get; set; }
            }
            """),
    };
}
