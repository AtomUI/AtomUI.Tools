namespace AtomUI.Tools.Agent.SourceGeneration.Tests.Fixtures;

/// <summary>Event and method knowledge fixtures (Task 6).</summary>
internal static partial class Fixture
{
    public const string EventReferenceDocsXml = """
        <?xml version="1.0"?>
        <doc>
            <assembly>
                <name>Avalonia.Controls</name>
            </assembly>
            <members>
                <member name="E:Avalonia.Controls.Button.Click">
                    <summary>Raised when the user clicks the button.</summary>
                </member>
                <member name="T:Avalonia.Controls.Button">
                    <summary>A button control.</summary>
                </member>
            </members>
        </doc>
        """;

    public static readonly (string Path, string Source)[] Events =
    {
        (KnowledgeExportsPath, """
            using AtomUI.Tools.Agent;
            using Fixture;

            // 组件
            [assembly: LLMsExport(typeof(FakeButton), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(FakeDialog), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(FakeTabs), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(FakeTag), LLMsCategory.General)]
            [assembly: LLMsExport(typeof(InheritDocButton), LLMsCategory.General)]

            // 排除
            [assembly: LLMsExclude(typeof(FakeDialog), nameof(FakeDialog.Hidden))]
            [assembly: LLMsExclude(typeof(FakeTabs), nameof(FakeTabs.Secret))]
            [assembly: LLMsExclude(typeof(FakeTag), nameof(FakeTag.HiddenEvent))]
            """),
        ("Fixture/FakeTag.cs", """
            using System;
            using Avalonia.Controls;
            using Avalonia.Interactivity;

            namespace Fixture;

            /// <summary>A fake tag.</summary>
            public class FakeTag : Control
            {
                public static readonly RoutedEvent<RoutedEventArgs> ClosedEvent =
                    RoutedEvent.Register<FakeTag, RoutedEventArgs>(nameof(Closed), RoutingStrategies.Bubble);

                public static readonly RoutedEvent<RoutedEventArgs> OpenedEvent =
                    RoutedEvent.Register<FakeTag, RoutedEventArgs>("Shown", RoutingStrategies.Bubble);

                public static readonly RoutedEvent<RoutedEventArgs> HiddenEvent =
                    RoutedEvent.Register<FakeTag, RoutedEventArgs>(nameof(Hidden), RoutingStrategies.Bubble);

                /// <summary>Raised when the tag is closed.</summary>
                public event EventHandler<RoutedEventArgs>? Closed
                {
                    add => AddHandler(ClosedEvent, value);
                    remove => RemoveHandler(ClosedEvent, value);
                }

                public event EventHandler<RoutedEventArgs>? Hidden
                {
                    add => AddHandler(HiddenEvent, value);
                    remove => RemoveHandler(HiddenEvent, value);
                }
            }

            public class FakeButton : Button
            {
            }
            """),
        ("Fixture/FakeTabs.cs", """
            using System;
            using System.ComponentModel;
            using Avalonia.Controls;

            namespace Fixture;

            public class FakeClosingEventArgs : CancelEventArgs
            {
            }

            public class FakeTabs : Control
            {
                /// <summary>Raised before a tab closes.</summary>
                public event EventHandler<FakeClosingEventArgs>? TabClosing;

                public event EventHandler? Changed;

                public event EventHandler? Secret;

                internal event EventHandler? Internal;

                public static event EventHandler? StaticChanged;
            }
            """),
        ("Fixture/FakeDialog.cs", """
            using System.Threading.Tasks;
            using Avalonia.Controls;

            namespace Fixture;

            public class DialogBase : Control
            {
                /// <summary>Dismisses the dialog.</summary>
                public void Dismiss()
                {
                }

                public virtual void Refresh()
                {
                }
            }

            public class FakeDialog : DialogBase
            {
                /// <summary>Shows a dialog.</summary>
                public static Task<bool> ShowAsync<TView>(string title, bool modal = true) where TView : Control, new()
                    => Task.FromResult(modal);

                public void Show(int count, params string[] names)
                {
                }

                public void Show(string name)
                {
                }

                public override void Refresh()
                {
                }

                public override string ToString() => "";

                public void Hidden()
                {
                }

                protected override void OnApplyTemplate(Avalonia.Controls.Primitives.TemplateAppliedEventArgs e)
                {
                }

                internal void Internal()
                {
                }

                public event System.EventHandler? Moved;
            }
            """),
        ("Fixture/InheritDocTag.cs", """
            namespace Fixture;

            /// <inheritdoc/>
            public class InheritDocButton : Avalonia.Controls.Button
            {
            }
            """),
    };
}
