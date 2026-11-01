using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Tests.Fixtures;
using Microsoft.CodeAnalysis;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.SourceGeneration.Tests;

public class EventMethodKnowledgeTests
{
    private const string ReferenceDocsPath = "/ref/Avalonia.Controls.xml";
    private const string KindKey = "build_metadata.AdditionalFiles.AtomUIAgentKnowledgeKind";

    private static readonly Dictionary<string, string> EnabledOptions = new Dictionary<string, string>
    {
        ["build_property.AtomUIAgentKnowledge"] = "true",
    };

    private static KnowledgeDocument Run(bool referenceDocs = false)
    {
        AdditionalText[]? files = null;
        Dictionary<string, IDictionary<string, string>>? options = null;
        if (referenceDocs)
        {
            files = new AdditionalText[] { new InMemoryAdditionalText(ReferenceDocsPath, Fixture.EventReferenceDocsXml) };
            options = new Dictionary<string, IDictionary<string, string>>
            {
                [ReferenceDocsPath] = new Dictionary<string, string> { [KindKey] = "ReferenceDocs" },
            };
        }

        return GeneratorHarness.ReadKnowledge(
            GeneratorHarness.Run(new DefaultAgentKnowledgeGenerator(), Fixture.Events, EnabledOptions, files, options))!;
    }

    private static ComponentKnowledge Component(string name, bool referenceDocs = false)
        => Run(referenceDocs).Components.Single(c => c.Name == name);

    private static EventKnowledge Event(string component, string name, bool referenceDocs = false)
        => Component(component, referenceDocs).Events.Single(e => e.Name == name);

    private static MethodKnowledge Method(string component, string name)
        => Component(component).Methods.Single(m => m.Name == name);

    private static string AvaloniaVersion()
    {
        var version = typeof(Avalonia.Controls.Button).Assembly.GetName().Version!;
        return $"{version.Major}.{version.Minor}.{version.Build}";
    }

    [Fact]
    public void RoutedEventMergesWithClrWrapper()
    {
        var e = Event("FakeTag", "Closed");
        (e.Kind, e.ArgsType, e.Id).ShouldBe(("routed", "Avalonia.Interactivity.RoutedEventArgs", "E:Fixture.FakeTag.Closed"));
        e.Summary.ShouldBe("Raised when the tag is closed.");
        e.DeclaredBy.ShouldBe("T:Fixture.FakeTag");
        Component("FakeTag").Events.Count(x => x.Name == "Closed").ShouldBe(1);
    }

    [Fact]
    public void RoutedEventNameIsTheRegisteredNameAndFallsBackToFieldId()
    {
        var shown = Event("FakeTag", "Shown");
        (shown.Kind, shown.Id).ShouldBe(("routed", "F:Fixture.FakeTag.OpenedEvent"));
        Component("FakeTag").Events.ShouldNotContain(x => x.Name == "Opened");
    }

    [Fact]
    public void IgnoredEventIsOmitted()
    {
        Component("FakeTag").Events.ShouldNotContain(x => x.Name == "Hidden");
        Component("FakeTabs").Events.ShouldNotContain(x => x.Name == "Secret");
    }

    [Fact]
    public void InheritedAvaloniaRoutedEventsAndClrEvents()
    {
        var click = Event("FakeButton", "Click");
        click.DeclaredBy.ShouldBe("T:Avalonia.Controls.Button@" + AvaloniaVersion());
        (click.Kind, click.ArgsType, click.Id).ShouldBe(("routed", "Avalonia.Interactivity.RoutedEventArgs", "E:Avalonia.Controls.Button.Click"));

        var closing = Event("FakeTabs", "TabClosing");
        (closing.Kind, closing.Cancelable, closing.ArgsType, closing.Id)
            .ShouldBe(("clr", true, "Fixture.FakeClosingEventArgs", "E:Fixture.FakeTabs.TabClosing"));
        closing.Summary.ShouldBe("Raised before a tab closes.");
    }

    [Fact]
    public void NonGenericClrEventHasEventArgsAndOnlyPublicInstanceEventsAreListed()
    {
        var changed = Event("FakeTabs", "Changed");
        (changed.Kind, changed.ArgsType, changed.Cancelable).ShouldBe(("clr", "System.EventArgs", false));
        var names = Component("FakeTabs").Events.Select(e => e.Name).ToList();
        names.ShouldNotContain("Internal");
        names.ShouldNotContain("StaticChanged");
    }

    [Fact]
    public void EventsAreOrderedOwnTypeFirstThenBaseChainByName()
    {
        var names = Component("FakeButton").Events.Select(e => (e.Name, e.DeclaredBy.StartsWith("T:Fixture", StringComparison.Ordinal))).ToList();
        names.Count.ShouldBeGreaterThan(1);
        var click = names.FindIndex(n => n.Name == "Click");
        names.Take(click).Select(n => n.Name).ShouldBe(names.Take(click).Select(n => n.Name).OrderBy(n => n, StringComparer.Ordinal));
        Component("FakeTabs").Events.Take(2).Select(e => e.Name).ShouldBe(new[] { "Changed", "TabClosing" });
    }

    [Fact]
    public void InheritedEventSummaryComesFromReferenceDocs()
    {
        Event("FakeButton", "Click").Summary.ShouldBeNull();
        Event("FakeButton", "Click", referenceDocs: true).Summary.ShouldBe("Raised when the user clicks the button.");
    }

    [Fact]
    public void PublicMethodsWithSignatures()
    {
        var m = Method("FakeDialog", "ShowAsync");
        m.Static.ShouldBeTrue();
        m.Signature.ShouldBe("Task<bool> ShowAsync<TView>(string title, bool modal = true) where TView : Control, new()");
        m.Id.ShouldBe("M:Fixture.FakeDialog.ShowAsync``1(System.String,System.Boolean)");
        m.DeclaredBy.ShouldBe("T:Fixture.FakeDialog");
        m.Summary.ShouldBe("Shows a dialog.");
        Component("FakeDialog").Methods.ShouldNotContain(x => x.Name == "OnApplyTemplate");
    }

    [Fact]
    public void ExcludedMethods()
    {
        var names = Component("FakeDialog").Methods.Select(m => m.Name).ToList();
        names.Count(n => n == "Refresh").ShouldBe(1);
        Component("FakeDialog").Methods.Single(m => m.Name == "Refresh").DeclaredBy.ShouldBe("T:Fixture.DialogBase");
        names.ShouldNotContain("ToString");
        names.ShouldNotContain("Hidden");
        names.ShouldNotContain("Internal");
        names.ShouldNotContain("add_Moved");
    }

    [Fact]
    public void OverloadsAndInheritedSourceMethodsAreOrdered()
    {
        var methods = Component("FakeDialog").Methods;
        methods.Select(m => m.Signature).ShouldBe(new[]
        {
            "void Show(int count, params string[] names)",
            "void Show(string name)",
            "Task<bool> ShowAsync<TView>(string title, bool modal = true) where TView : Control, new()",
            "void Dismiss()",
            "void Refresh()",
        });
        methods.Skip(3).Select(m => m.DeclaredBy).ShouldAllBe(d => d == "T:Fixture.DialogBase");
    }

    [Fact]
    public void ComponentSummaryResolvesInheritdocFromReferenceDocs()
    {
        Component("InheritDocButton").Summary.ShouldBeNull();
        Component("InheritDocButton", referenceDocs: true).Summary.ShouldBe("A button control.");
    }
}
