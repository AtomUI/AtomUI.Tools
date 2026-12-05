using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Knowledge.Tests;

public class JsonOutTests
{
    [Fact]
    public void CompactModeHasNoInsignificantWhitespace()
    {
        var writer = new JsonOut(indented: false);
        writer.BeginObject();
        writer.Str("a", "x");
        writer.Strings("b", ["1", "2"]);
        writer.EndObject();

        writer.ToString().ShouldBe("""{"a":"x","b":["1","2"]}""");
    }

    [Fact]
    public void OptionalWritersOmitEmptyValues()
    {
        var writer = new JsonOut(indented: false);
        writer.BeginObject();
        writer.OptBool("t", false);
        writer.OptStrings("s", []);
        writer.OptObjects<int>("o", [], (_, _) => { });
        writer.Str("k", "v");
        writer.EndObject();

        writer.ToString().ShouldBe("""{"k":"v"}""");
    }

    [Fact]
    public void LocalizedTextKeepsFirstInsertionOrder()
    {
        var text = LocalizedText.Of("cn", "初稿");
        text.Set("en", "Text");
        text.Set("cn", "定稿");

        text.ToArray().ShouldBe([new("cn", "定稿"), new("en", "Text")]);
        text.TryGet("cn", out var translation).ShouldBeTrue();
        translation.ShouldBe("定稿");
    }
}
