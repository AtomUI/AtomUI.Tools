namespace AtomUI.Tools.Agent.SourceGeneration.Tests.Fixtures;

/// <summary>Fixture product sources compiled into the "FixtureLib" assembly by <see cref="GeneratorHarness"/>.</summary>
internal static partial class Fixture
{
    public static readonly (string Path, string Source)[] Basic =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(Button), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General)]
            """),
        ("Fixture/AssemblyInfo.cs", """
            using Avalonia.Metadata;

            [assembly: XmlnsDefinition("https://fake.net", "Fixture")]
            [assembly: XmlnsPrefix("https://fake.net", "fk")]
            """),
        ("Fixture/FakeButton.cs", """
            namespace Fixture;

            /// <summary>A fake button.</summary>
            public class FakeButton : Avalonia.Controls.Button
            {
            }

            /// <summary>Same name as the Avalonia button.</summary>
            public class Button : Avalonia.Controls.Button
            {
            }

            /// <summary>Not a component.</summary>
            public class InternalHelper : Avalonia.Controls.Control
            {
            }
            """),
    };

    public static readonly (string Path, string Source)[] Docs =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(FakeList), LLMsCategory.DataDisplay)]
            """),
        ("Fixture/FakeList.cs", """
            using System.Collections.Generic;

            namespace Fixture;

            /// <summary>
            ///   Shows <see cref="P:Fixture.FakeList.Items"/> of type
            ///   <see cref="T:Fixture.FakeItem"/>;   use <see langword="null"/>
            ///   to reset &amp; retry.
            /// </summary>
            public class FakeList : Avalonia.Controls.ItemsControl
            {
            }

            public class FakeItem
            {
            }
            """),
    };

    public static readonly (string Path, string Source)[] Undocumented =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(FakeTag), LLMsCategory.DataDisplay)]
            """),
        ("Fixture/FakeTag.cs", """
            namespace Fixture;

            public class FakeTag : Avalonia.Controls.Control
            {
            }
            """),
    };

    public static readonly (string Path, string Source)[] Kinds =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture.Kinds;

            // 组件
            [assembly: LLMsExport(typeof(Alpha), LLMsCategory.General, Kind = LLMsExportKind.Control)]
            [assembly: LLMsExport(typeof(FakeMenuItem), LLMsCategory.Navigation, Kind = LLMsExportKind.Item)]
            [assembly: LLMsExport(typeof(FakeService), LLMsCategory.Feedback, Kind = LLMsExportKind.Service)]
            [assembly: LLMsExport(typeof(Popup), LLMsCategory.Feedback)]
            [assembly: LLMsExport(typeof(Outer.NestedPanel), LLMsCategory.Other)]
            [assembly: LLMsExport(typeof(FakeHelper), LLMsCategory.Other, Kind = LLMsExportKind.Helper)]
            """),
        ("Fixture/Kinds.cs", """
            namespace Fixture.Kinds
            {
                /// <summary>Base of the service.</summary>
                public class FakeServiceBase
                {
                }

                /// <summary>A service.</summary>
                public class FakeService : FakeServiceBase
                {
                }

                /// <summary>A helper.</summary>
                public static class FakeHelper
                {
                }

                /// <summary>An item.</summary>
                public class FakeMenuItem : Avalonia.Controls.MenuItem
                {
                }

                /// <summary>An explicit control.</summary>
                public class Alpha : Avalonia.Controls.Control
                {
                }

                /// <summary>Same name as a primitive.</summary>
                public class Popup : Avalonia.Controls.Control
                {
                }

                public class Outer
                {
                    /// <summary>A nested component.</summary>
                    public class NestedPanel : Avalonia.Controls.Panel
                    {
                    }
                }
            }
            """),
    };

    public static readonly (string Path, string Source)[] MultiXmlns =
    {
        ("Fixture/AssemblyInfo.cs", """
            using Avalonia.Metadata;

            [assembly: XmlnsDefinition("https://zeta.net", "Fixture.Zeta")]
            [assembly: XmlnsDefinition("https://fake.net", "Fixture.Controls")]
            [assembly: XmlnsDefinition("https://fake.net", "Fixture")]
            [assembly: XmlnsDefinition("https://fake.net", "Fixture")]
            [assembly: XmlnsPrefix("https://fake.net", "fk")]
            [assembly: XmlnsPrefix("https://unused.net", "un")]
            """),
    };

    public static readonly (string Path, string Source)[] RichDocs =
    {
        ("Fixture/RichDocs.cs", """
            namespace Fixture;

            public class RichDocs
            {
                /// <summary>Calls <c>Run</c> with <paramref name="count"/> items of <see cref="RichDocs"/>
                /// or <see cref="M:Fixture.RichDocs.Run(System.Int32)">the runner</see> via <typeparamref name="T"/>.</summary>
                public void Run<T>(int count)
                {
                }

                /// <summary>   </summary>
                public int Blank { get; set; }

                /// <remarks>No summary here.</remarks>
                public int RemarksOnly { get; set; }
            }
            """),
    };

    public static readonly (string Path, string Source)[] Hidden =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture.Hidden;

            // 组件
            [assembly: LLMsExport(typeof(IgnoredComponent), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(InternalComponent), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(InternalOuter.NestedInInternal), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(Visible), LLMsCategory.General)]

            // 排除
            [assembly: LLMsExclude(typeof(IgnoredComponent))]
            """),
        ("Fixture/Hidden.cs", """
            namespace Fixture.Hidden
            {
                /// <summary>Visible.</summary>
                public class Visible : Avalonia.Controls.Control
                {
                }

                /// <summary>Internal component.</summary>
                internal class InternalComponent : Avalonia.Controls.Control
                {
                }

                internal class InternalOuter
                {
                    /// <summary>Public, nested in an internal type.</summary>
                    public class NestedInInternal : Avalonia.Controls.Control
                    {
                    }
                }

                /// <summary>Ignored component.</summary>
                public class IgnoredComponent : Avalonia.Controls.Control
                {
                }
            }
            """),
    };
}
