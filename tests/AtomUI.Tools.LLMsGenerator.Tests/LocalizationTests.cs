using AtomUI.Tools.LLMsGenerator.Localization;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class LocalizationTests
{
    [Fact]
    public void BuiltInLanguagesCoverEveryIndexSection()
    {
        foreach (var code in LLMsLanguages.SupportedCodes)
        {
            LLMsLanguages.Get(code).IndexSectionTitles.Keys.ShouldBe(LLMsSectionIds.IndexOrder, ignoreOrder: true);
        }
    }

    [Fact]
    public void SemanticTitlesCoverEverySemanticSection()
    {
        LLMsSectionIds.SemanticTitles.Keys.ShouldBe(LLMsSectionIds.SemanticOrder, ignoreOrder: true);
    }

    [Fact]
    public void PinnedTitlesAndMarkersMatchContract()
    {
        var cn = LLMsLanguages.Get("cn");
        var en = LLMsLanguages.Get("en");

        cn.IndexSectionTitles[LLMsSectionIds.Theme].ShouldBe("主题与 Design Token");
        en.IndexSectionTitles[LLMsSectionIds.Package].ShouldBe("Package and Namespaces");
        cn.GeneratedMarker.ShouldStartWith("生成产物：由源文档生成，不要手工编辑。");
        en.GeneratedMarker.ShouldStartWith("Generated file: produced from source documents, do not edit by hand.");
        cn.GeneratedMarker.ShouldNotStartWith("> ");
        en.GeneratedMarker.ShouldNotStartWith("> ");
        (cn.SummaryKey, cn.SummaryMaxLength, cn.GalleryCulture).ShouldBe(("摘要", 80, "zh-CN"));
        (en.SummaryKey, en.SummaryMaxLength, en.GalleryCulture).ShouldBe(("Summary", 160, "en-US"));
        cn.SemanticTitleFormat.ShouldBe("{0} 语义结构");
        en.SemanticTitleFormat.ShouldBe("{0} Semantic Structure");
        Should.Throw<InvalidOperationException>(() => LLMsLanguages.Get("jp")).Message.ShouldContain("Unsupported language 'jp'");
    }

    [Fact]
    public void SupportedCodesAreCnAndEn()
    {
        LLMsLanguages.SupportedCodes.ShouldBe(["cn", "en"]);
        LLMsLanguages.IsSupported("cn").ShouldBeTrue();
        LLMsLanguages.IsSupported("en").ShouldBeTrue();
        LLMsLanguages.IsSupported("jp").ShouldBeFalse();
    }

    [Fact]
    public void SectionIdForTitleResolvesIndexAndSemanticTitles()
    {
        var cn = LLMsLanguages.Get("cn");
        var en = LLMsLanguages.Get("en");

        LLMsLanguages.SectionIdForTitle(cn, "公共 API").ShouldBe(LLMsSectionIds.Api);
        LLMsLanguages.SectionIdForTitle(en, "Public API").ShouldBe(LLMsSectionIds.Api);
        LLMsLanguages.SectionIdForTitle(en, "Semantic Parts").ShouldBe(LLMsSectionIds.SemanticParts);
        LLMsLanguages.SectionIdForTitle(cn, "Public API").ShouldBeNull();
        LLMsLanguages.SectionIdForTitle(cn, "未知章节").ShouldBeNull();
    }
}
