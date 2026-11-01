using System.Diagnostics;
using System.Reflection;
using AtomUI.Tools.Agent;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Knowledge.Tests;

public class AnnotationsTests
{
    [Fact]
    public void ExportAttributesAreAssemblyLevelConditionalAndMultiple()
    {
        foreach (var t in new[] { typeof(LLMsExportAttribute), typeof(LLMsExportDataTypesAttribute), typeof(LLMsExcludeAttribute) })
        {
            t.GetCustomAttribute<ConditionalAttribute>()!.ConditionString.ShouldBe("ATOMUI_AGENT_KNOWLEDGE");
            var usage = t.GetCustomAttribute<AttributeUsageAttribute>()!;
            (usage.ValidOn, usage.AllowMultiple).ShouldBe((AttributeTargets.Assembly, true));
        }
        var e = new LLMsExportAttribute(typeof(object), LLMsCategory.General);
        (e.Kind, e.ItemsProperty, e.ItemData.Length, e.Group).ShouldBe((LLMsExportKind.Control, "ItemsSource", 0, (string?)null));
        new LLMsExcludeAttribute(typeof(object)).Member.ShouldBeNull();
        new LLMsExcludeAttribute(typeof(object), "X").Member.ShouldBe("X");
        typeof(LLMsExportKind).GetEnumNames().ShouldBe(new[] { "Control", "Item", "Service", "Helper" });
        typeof(LLMsCategory).GetEnumNames().ShouldBe(new[] { "General", "Layout", "Navigation", "DataEntry", "DataDisplay", "Feedback", "Window", "Visualization", "Code", "AI", "Other" });
    }
}
