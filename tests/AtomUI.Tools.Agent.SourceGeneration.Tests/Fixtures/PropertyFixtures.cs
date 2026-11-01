namespace AtomUI.Tools.Agent.SourceGeneration.Tests.Fixtures;

/// <summary>Property knowledge fixtures (Task 5).</summary>
internal static partial class Fixture
{
    public static readonly (string Path, string Source)[] Properties =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(FakeCompactSpace), LLMsCategory.Layout)]
            [assembly: LLMsExport(typeof(FakeSpace), LLMsCategory.Layout)]
            [assembly: LLMsExport(typeof(FakeSelect), LLMsCategory.DataEntry)]
            [assembly: LLMsExport(typeof(FakeCard), LLMsCategory.DataDisplay)]
            [assembly: LLMsExport(typeof(FakeList), LLMsCategory.DataDisplay)]
            [assembly: LLMsExport(typeof(FakeTag), LLMsCategory.DataDisplay)]
            [assembly: LLMsExport(typeof(FakeTip), LLMsCategory.Feedback, Kind = LLMsExportKind.Helper)]

            // 排除
            [assembly: LLMsExclude(typeof(FakeButton), nameof(FakeButton.Hidden))]
            [assembly: LLMsExclude(typeof(FakeButton), nameof(FakeButton.InternalStateProperty))]
            """),
        ("Fixture/Enums.cs", """
            namespace Fixture;

            public enum IconPlacement { Start, End }

            public enum SizeType { Small, Middle, Large }
            """),
        ("Fixture/SharedSize.cs", """
            using Avalonia;

            namespace Fixture;

            public class SharedSize : AvaloniaObject
            {
                public static readonly StyledProperty<SizeType> SizeTypeProperty =
                    AvaloniaProperty.Register<SharedSize, SizeType>(nameof(SizeType), SizeType.Middle);
            }
            """),
        ("Fixture/FakeButton.cs", """
            using System;
            using Avalonia;
            using Avalonia.Controls;
            using Avalonia.Data;

            namespace Fixture;

            /// <summary>A fake button.</summary>
            public class FakeButton : Button
            {
                public static readonly StyledProperty<IconPlacement> IconPlacementProperty =
                    AvaloniaProperty.Register<FakeButton, IconPlacement>(nameof(IconPlacement), IconPlacement.Start);

                /// <summary>Field docs for IsOpen.</summary>
                public static readonly StyledProperty<bool> IsOpenProperty =
                    AvaloniaProperty.Register<FakeButton, bool>(
                        nameof(IsOpen),
                        inherits: true,
                        defaultBindingMode: BindingMode.TwoWay);

                public static readonly StyledProperty<string?> LegacyTypeProperty =
                    AvaloniaProperty.Register<FakeButton, string?>(nameof(LegacyType), defaultValue: new string('x',   3));

                public static readonly StyledProperty<int> InternalStateProperty =
                    AvaloniaProperty.Register<FakeButton, int>(nameof(InternalState));

                /// <summary>Where the icon is placed relative to the content.</summary>
                public IconPlacement IconPlacement
                {
                    get => GetValue(IconPlacementProperty);
                    set => SetValue(IconPlacementProperty, value);
                }

                public bool IsOpen
                {
                    get => GetValue(IsOpenProperty);
                    set => SetValue(IsOpenProperty, value);
                }

                [Obsolete("Use Color instead.")]
                public string? LegacyType
                {
                    get => GetValue(LegacyTypeProperty);
                    set => SetValue(LegacyTypeProperty, value);
                }

                public int InternalState
                {
                    get => GetValue(InternalStateProperty);
                    set => SetValue(InternalStateProperty, value);
                }

                public object? Hidden { get; set; }
            }
            """),
        ("Fixture/FakeSpace.cs", """
            using Avalonia;
            using Avalonia.Controls;

            namespace Fixture;

            public class FakeSpace : Control
            {
                public static readonly StyledProperty<SizeType> SizeTypeProperty = SharedSize.SizeTypeProperty.AddOwner<FakeSpace>();

                static FakeSpace()
                {
                    SizeTypeProperty.OverrideDefaultValue<FakeSpace>(SizeType.Small);
                    SizeTypeProperty.OverrideDefaultValue<FakeOther>(SizeType.Large);
                }

                public SizeType SizeType
                {
                    get => GetValue(SizeTypeProperty);
                    set => SetValue(SizeTypeProperty, value);
                }
            }

            public class FakeCompactSpace : FakeSpace
            {
                static FakeCompactSpace() => SharedSize.SizeTypeProperty.OverrideMetadata<FakeCompactSpace>(
                    new StyledPropertyMetadata<SizeType>(SizeType.Large));
            }

            public class FakeOther : Control
            {
            }
            """),
        ("Fixture/FakeList.cs", """
            using Avalonia;
            using Avalonia.Controls;

            namespace Fixture;

            public class FakeList : Control
            {
                public static readonly DirectProperty<FakeList, bool> IsValidProperty =
                    AvaloniaProperty.RegisterDirect<FakeList, bool>(nameof(IsValid), o => o.IsValid);

                public static readonly DirectProperty<FakeList, int> CountProperty =
                    AvaloniaProperty.RegisterDirect<FakeList, int>(nameof(Count), o => o.Count, (o, v) => o.Count = v);

                private bool _isValid;
                private int _count;

                public bool IsValid
                {
                    get => _isValid;
                    private set => SetAndRaise(IsValidProperty, ref _isValid, value);
                }

                public int Count
                {
                    get => _count;
                    set => SetAndRaise(CountProperty, ref _count, value);
                }
            }
            """),
        ("Fixture/FakeTip.cs", """
            using Avalonia;
            using Avalonia.Controls;

            namespace Fixture;

            public class FakeTip
            {
                public static readonly AttachedProperty<string?> TipProperty =
                    AvaloniaProperty.RegisterAttached<FakeTip, Control, string?>("Tip");
            }

            public class FakeTag : Control
            {
                public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<FakeTag, string?>("Text");

                public string? Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
            }
            """),
        ("Fixture/FakeSelect.cs", """
            using System;
            using Avalonia.Controls;

            namespace Fixture;

            public class FakeSelect : Control
            {
                /// <summary>Filters the options.</summary>
                public Func<object, bool>? Filter { get; set; }

                public string? Key { get; init; }

                public int Total => 0;

                public bool Busy { get; private set; }

                public static int Shared { get; set; }

                public int this[int index] => index;

                internal int Internal { get; set; }
            }
            """),
        ("Fixture/FakeCard.cs", """
            using Avalonia;
            using Avalonia.Controls;
            using Avalonia.Controls.Templates;
            using Avalonia.Metadata;

            namespace Fixture;

            public class FakeCard : ContentControl
            {
                public static readonly StyledProperty<object?> ExtraProperty =
                    AvaloniaProperty.Register<FakeCard, object?>(nameof(Extra));

                public static readonly StyledProperty<IDataTemplate?> ExtraTemplateProperty =
                    AvaloniaProperty.Register<FakeCard, IDataTemplate?>(nameof(ExtraTemplate));

                public static readonly StyledProperty<string?> TitleTemplateProperty =
                    AvaloniaProperty.Register<FakeCard, string?>(nameof(TitleTemplate));

                [DependsOn(nameof(ExtraTemplate))]
                public object? Extra
                {
                    get => GetValue(ExtraProperty);
                    set => SetValue(ExtraProperty, value);
                }

                public IDataTemplate? ExtraTemplate
                {
                    get => GetValue(ExtraTemplateProperty);
                    set => SetValue(ExtraTemplateProperty, value);
                }

                public string? TitleTemplate
                {
                    get => GetValue(TitleTemplateProperty);
                    set => SetValue(TitleTemplateProperty, value);
                }

                public string? Title { get; set; }

                [Content]
                public object? Body { get; set; }
            }
            """),
    };

    public static readonly (string Path, string Source)[] PropertyDocs =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(FakeDoc), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(FakeDocButton), LLMsCategory.General)]
            """),
        ("Fixture/FakeDocs.cs", """
            using Avalonia.Controls;

            namespace Fixture;

            public interface ICaptioned
            {
                /// <summary>Interface docs.</summary>
                string? Note { get; set; }
            }

            public class FakeDocBase : Control
            {
                /// <summary>Base docs.</summary>
                public virtual string? Caption { get; set; }

                /// <summary>Cref target docs.</summary>
                public string? Target { get; set; }
            }

            public class FakeDoc : FakeDocBase, ICaptioned
            {
                /// <inheritdoc/>
                public override string? Caption { get; set; }

                /// <inheritdoc/>
                public string? Note { get; set; }

                /// <inheritdoc cref="FakeDocBase.Target"/>
                public string? Pointer { get; set; }

                /// <inheritdoc cref="Loop"/>
                public string? Loop { get; set; }

                /// <inheritdoc/>
                public string? Orphan { get; set; }
            }

            public class FakeDocButton : Button
            {
            }
            """),
    };

    public const string ReferenceDocsXml = """
        <?xml version="1.0"?>
        <doc>
            <assembly>
                <name>Avalonia.Controls</name>
            </assembly>
            <members>
                <member name="P:Avalonia.Controls.Primitives.TemplatedControl.Foreground">
                    <summary>
                    Gets or sets the <see cref="T:Avalonia.Media.IBrush"/> used to draw text.
                    </summary>
                </member>
                <member name="P:Avalonia.Controls.Primitives.TemplatedControl.Padding">
                    <inheritdoc cref="P:Avalonia.Controls.Primitives.TemplatedControl.Foreground"/>
                </member>
                <member name="P:Avalonia.Controls.Primitives.TemplatedControl.CornerRadius">
                    <inheritdoc cref="P:Avalonia.Controls.Primitives.TemplatedControl.BorderThickness"/>
                </member>
                <member name="P:Avalonia.Controls.Primitives.TemplatedControl.BorderThickness">
                    <inheritdoc cref="P:Avalonia.Controls.Primitives.TemplatedControl.CornerRadius"/>
                </member>
            </members>
        </doc>
        """;

    public static readonly (string Path, string Source)[] Unresolved =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(FakeBroken), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(FakeOrphan), LLMsCategory.General)]
            """),
        ("Fixture/Broken.cs", """
            using Avalonia;
            using Avalonia.Controls;

            namespace Fixture;

            public class FakeBroken : Control
            {
                public static readonly StyledProperty<Missing> BadProperty = AvaloniaProperty.Register<FakeBroken, Missing>(nameof(Bad));

                public static readonly StyledProperty<int> GoodProperty = AvaloniaProperty.Register<FakeBroken, int>(nameof(Good), 1);

                public Missing Bad { get => GetValue(BadProperty); set => SetValue(BadProperty, value); }

                public int Good { get => GetValue(GoodProperty); set => SetValue(GoodProperty, value); }

                public System.Collections.Generic.List<AlsoMissing>? Items { get; set; }
            }

            public class FakeOrphan : MissingBase
            {
                public int Value { get; set; }
            }
            """),
    };

    /// <summary>One part of <c>FakePartial</c>; it also carries the declaration file, used together with <see cref="PartialB"/>.</summary>
    public static readonly (string Path, string Source)[] PartialA =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(FakePartial), LLMsCategory.General)]
            """),
        ("Fixture/FakePartial.A.cs", """
            using Avalonia;
            using Avalonia.Controls;

            namespace Fixture;

            public partial class FakePartial : Control
            {
                public static readonly StyledProperty<int> ZetaProperty = AvaloniaProperty.Register<FakePartial, int>(nameof(Zeta), 3);

                public int Zeta { get => GetValue(ZetaProperty); set => SetValue(ZetaProperty, value); }

                public string? Mike { get; set; }
            }
            """),
    };

    public static readonly (string Path, string Source)[] PartialB =
    {
        ("Fixture/FakePartial.B.cs", """
            using Avalonia;

            namespace Fixture;

            public partial class FakePartial
            {
                public static readonly StyledProperty<string?> AlphaProperty = AvaloniaProperty.Register<FakePartial, string?>(nameof(Alpha), "a");

                static FakePartial() => ZetaProperty.OverrideDefaultValue<FakePartial>(7);

                public string? Alpha { get => GetValue(AlphaProperty); set => SetValue(AlphaProperty, value); }

                public bool Bravo { get; set; }
            }
            """),
    };
}
