using AtomUI.Tools.Agent.Knowledge.Versioning;
using AtomUI.Tools.Agent.Docs.Publish;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Docs.Tests;

public class VersioningTests
{
    [Fact]
    public void ParsesReleaseAndPrerelease()
    {
        var v = ProductVersion.Parse("6.2.0-beta.1");

        (v.Major, v.Minor, v.Patch).ShouldBe((6, 2, 0));
        v.Prerelease.ShouldBe(["beta", "1"]);
        v.IsPrerelease.ShouldBeTrue();
        v.MajorMinor.ShouldBe("6.2");
        v.ToString().ShouldBe("6.2.0-beta.1");
    }

    [Theory]
    [InlineData("v6.1.4")]
    [InlineData("6.1")]
    [InlineData("6.1.4+build.5")]
    [InlineData("06.1.4")]
    [InlineData("6.1.4-")]
    [InlineData("6.1.4-beta.01")]
    [InlineData("")]
    [InlineData("6.1.4 ")]
    public void RejectsInvalidVersions(string text)
    {
        ProductVersion.TryParse(text, out _).ShouldBeFalse();
        Should.Throw<FormatException>(() => ProductVersion.Parse(text)).Message.ShouldContain("is not a valid product version");
    }

    [Fact]
    public void OrdersBySemVerPrecedence()
    {
        string[] ordered =
        [
            "1.0.0-alpha", "1.0.0-alpha.1", "1.0.0-alpha.beta", "1.0.0-beta",
            "1.0.0-beta.2", "1.0.0-beta.11", "1.0.0-rc.1", "1.0.0", "1.0.1", "1.10.0"
        ];

        ordered.Reverse().Select(ProductVersion.Parse).Order().Select(v => v.ToString()).ShouldBe(ordered);
    }

    [Fact]
    public void LatestPrefersReleaseOverPrerelease()
    {
        PublicationVersions.SelectLatest(Parse("6.1.3", "6.1.4", "6.2.0-beta.1"))!.ToString().ShouldBe("6.1.4");
        PublicationVersions.SelectLatest(Parse("6.2.0-beta.1", "6.2.0-beta.2"))!.ToString().ShouldBe("6.2.0-beta.2");
        PublicationVersions.SelectLatest([]).ShouldBeNull();
    }

    [Fact]
    public void HistoryListsHighestPerMinorExcludingLatestSeries()
    {
        var versions = Parse("5.3.1", "5.3.2", "6.0.8", "6.0.9", "6.1.3", "6.1.4", "6.2.0-beta.1");

        PublicationVersions.SelectHistory(versions, ProductVersion.Parse("6.1.4"))
                       .Select(v => v.ToString()).ShouldBe(["6.2.0-beta.1", "6.0.9", "5.3.2"]);
    }

    [Fact]
    public void EqualityFollowsPrecedence()
    {
        var a = ProductVersion.Parse("1.2.3-rc.1");
        var b = ProductVersion.Parse("1.2.3-rc.1");

        a.Equals(b).ShouldBeTrue();
        a.GetHashCode().ShouldBe(b.GetHashCode());
        a.Equals(ProductVersion.Parse("1.2.3")).ShouldBeFalse();
    }

    private static ProductVersion[] Parse(params string[] texts)
    {
        return texts.Select(ProductVersion.Parse).ToArray();
    }
}
