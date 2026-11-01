namespace AtomUI.Tools.Agent.SourceGeneration.Tests.Fixtures;

/// <summary>Enum, data type, item data, pseudo class and template part fixtures (Task 7).</summary>
internal static partial class Fixture
{
    public static readonly (string Path, string Source)[] Types =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(FakeRecordTabs), LLMsCategory.General, ItemData = new[] { typeof(FakeRecordData) }, ItemsProperty = "Missing")]
            [assembly: LLMsExport(typeof(FakeTabs), LLMsCategory.General, ItemData = new[] { typeof(IFakeTabData) })]

            // 数据类型
            [assembly: LLMsExportDataTypes(typeof(FakeIgnoredData), typeof(FakeInternalData))]

            // 排除
            [assembly: LLMsExclude(typeof(FakeIgnoredData))]
            [assembly: LLMsExclude(typeof(FakeNotExported))]
            [assembly: LLMsExclude(typeof(FakeTabData), nameof(FakeTabData.Hidden))]
            """),
        ("Fixture/Enums.cs", """
            using System;

            namespace Fixture;

            /// <summary>Color kinds.</summary>
            public enum FakeColor
            {
                Default = 0,

                /// <summary>Primary color.</summary>
                Primary = 1,
            }

            [Flags]
            public enum FakeButtons
            {
                None = 0,
                Left = 1,
                Right = 2,
            }

            public enum FakeDataKind : byte
            {
                A = 1,
                B = 2,
            }

            public enum FakeHuge : ulong
            {
                Small = 1,
                Huge = 18446744073709551615,
            }

            public enum FakeUnused
            {
                X,
            }

            internal enum FakeInternal
            {
                X,
            }
            """),
        ("Fixture/FakePseudo.cs", """
            namespace Fixture;

            public static class FakePseudo
            {
                /// <summary>Loading state.</summary>
                public const string Loading = ":loading";

                public const string Plain = ":plain";
            }
            """),
        ("Fixture/FakeButton.cs", """
            using Avalonia;
            using Avalonia.Controls;
            using Avalonia.Controls.Metadata;

            namespace Fixture;

            [PseudoClasses(":base")]
            [TemplatePart("PART_Base", typeof(Control))]
            [TemplatePart("PART_Dup", typeof(Control))]
            public class FakeButtonBase : Control
            {
            }

            [PseudoClasses(FakePseudo.Loading, ":danger")]
            [PseudoClasses(FakePseudo.Plain, ":loading", ":base")]
            [TemplatePart("PART_Icon", typeof(Control))]
            [TemplatePart("PART_Dup", typeof(TextBlock))]
            public class FakeButton : FakeButtonBase
            {
                public static readonly StyledProperty<FakeColor?> ColorProperty =
                    AvaloniaProperty.Register<FakeButton, FakeColor?>(nameof(Color));

                public FakeColor? Color
                {
                    get => GetValue(ColorProperty);
                    set => SetValue(ColorProperty, value);
                }

                public FakeHuge Huge { get; set; }

                public void SetButtons(FakeButtons buttons, int count)
                {
                }
            }
            """),
        ("Fixture/FakeTabs.cs", """
            using Avalonia.Controls;

            namespace Fixture;

            public interface IFakeTabData
            {
                /// <summary>The tab title.</summary>
                string Title { get; }
            }

            public class FakeTabData : IFakeTabData
            {
                public string Title { get; set; } = "";

                public FakeDataKind Kind { get; set; }

                public string Hidden { get; set; } = "";

                internal string Internal { get; set; } = "";

                public static string Shared { get; set; } = "";
            }

            public record FakeRecordData(string Name);

            internal class FakeInternalData
            {
            }

            public class FakeIgnoredData
            {
            }

            /// <summary>Would be exported automatically (implements item data); excluded.</summary>
            public class FakeNotExported : IFakeTabData
            {
                public string Title => "";
            }

            public class FakeTabs : ItemsControl
            {
            }

            public class FakeRecordTabs : ItemsControl
            {
            }
            """),
    };
}
