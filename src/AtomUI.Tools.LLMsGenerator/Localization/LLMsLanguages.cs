namespace AtomUI.Tools.LLMsGenerator.Localization;

public static class LLMsLanguages
{
    private static readonly LLMsLanguage Cn = new()
    {
        Code = "cn",
        GeneratedMarker = "生成产物：由源文档生成，不要手工编辑。修改内容请回到控件文档、源码 public surface、Token 类型或生成数据、Gallery ShowCase 或源码结构。",
        SummaryKey = "摘要",
        SummaryMaxLength = 80,
        GalleryCulture = "zh-CN",
        IndexSectionTitles = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [LLMsSectionIds.Overview] = "概述",
            [LLMsSectionIds.Package] = "包与命名空间",
            [LLMsSectionIds.Usage] = "何时使用",
            [LLMsSectionIds.Api] = "公共 API",
            [LLMsSectionIds.Events] = "事件与命令",
            [LLMsSectionIds.Examples] = "使用示例",
            [LLMsSectionIds.State] = "状态模型",
            [LLMsSectionIds.Theme] = "主题与 Design Token",
            [LLMsSectionIds.Aot] = "AOT 与裁剪注意事项",
            [LLMsSectionIds.Source] = "源码索引",
            [LLMsSectionIds.Related] = "相关文档"
        },
        SemanticTitleFormat = "{0} 语义结构",
        EmptySectionText = "源文档未提供该章节的可抽取内容。",
        PackageItemHeader = "项",
        PackageValueHeader = "值",
        NuGetPackageLabel = "NuGet 包",
        DotNetNamespaceLabel = ".NET 命名空间",
        AxamlNamespaceLabel = "AXAML 命名空间",
        GalleryPageLabel = "Gallery 页面",
        StatusLabel = "状态",
        EventsFallbackFormat = "{0} 的事件与命令以控件文档、源码 public surface 和 Avalonia 基类契约为准；生成器不从源码发明额外事件。",
        ExamplesIntro = "稳定示例来源于 Gallery ShowCase 和源码查看片段。生成器只输出可从 `ShowCaseItem` 追溯的示例，不维护第二套手写示例。",
        TokenSourceLabel = "Token 来源：",
        TokenBoundaryLabel = "Token 边界：",
        InvariantsLabel = "维护不变量：",
        AbstractAxamlFallback = "未定位到可生成抽象 AXAML 结构的 ControlTheme 模板。生成器不会根据 semantic parts 发明 AXAML 节点；请以 Template Parts、主题文件和源码索引为准。",
        CompositionFallback = "该控件主要由 public 控件和 ControlTheme 模板直接表达，没有额外运行时组合层。",
        SourceOverviewLinkFormat = "- 源设计文档：`{0}`",
        SourceImplementationLinkFormat = "- 实现文档：`{0}`",
        SourceChangelogLinkFormat = "- 变更记录：`{0}`",
        SourceTokenLinkFormat = "- Token 文档：`{0}`",
        SourceSemanticPartLinkFormat = "- Semantic Part 文档：`{0}`",
        SemanticDocLineFormat = "- 语义结构：`./semantic-{0}.md`",
        LanguageDisplayName = "中文",
        LabelSeparator = "：",
        OtherLanguagesLabel = "其他语言",
        CurrentVersionFormat = "当前版本：`{0}`",
        DocsSectionTitle = "Docs",
        FullDocsLink = "全量文档",
        FullDocsNote = "全部控件的完整文档",
        SmallDocsLink = "精简文档",
        SmallDocsNote = "每个控件的概述、包与命名空间、何时使用与公共 API",
        SemanticAggregateLink = "语义聚合",
        SemanticAggregateNote = "全部控件的语义结构",
        SemanticDocLinkFormat = "{0} 语义结构",
        SemanticDocNote = "Semantic Parts、模板部件、伪类与主题边界"
    };

    private static readonly LLMsLanguage En = new()
    {
        Code = "en",
        GeneratedMarker = "Generated file: produced from source documents, do not edit by hand. Change the control docs, public source surface, token types or generated data, Gallery ShowCase, or source structure instead.",
        SummaryKey = "Summary",
        SummaryMaxLength = 160,
        GalleryCulture = "en-US",
        IndexSectionTitles = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [LLMsSectionIds.Overview] = "Overview",
            [LLMsSectionIds.Package] = "Package and Namespaces",
            [LLMsSectionIds.Usage] = "When to Use",
            [LLMsSectionIds.Api] = "Public API",
            [LLMsSectionIds.Events] = "Events and Commands",
            [LLMsSectionIds.Examples] = "Examples",
            [LLMsSectionIds.State] = "State Model",
            [LLMsSectionIds.Theme] = "Theme and Design Tokens",
            [LLMsSectionIds.Aot] = "AOT and Trimming",
            [LLMsSectionIds.Source] = "Source Index",
            [LLMsSectionIds.Related] = "Related Docs"
        },
        SemanticTitleFormat = "{0} Semantic Structure",
        EmptySectionText = "The source documents provide no extractable content for this section.",
        PackageItemHeader = "Item",
        PackageValueHeader = "Value",
        NuGetPackageLabel = "NuGet package",
        DotNetNamespaceLabel = ".NET namespace",
        AxamlNamespaceLabel = "AXAML namespace",
        GalleryPageLabel = "Gallery page",
        StatusLabel = "Status",
        EventsFallbackFormat = "Events and commands of {0} follow the control docs, the public source surface and the Avalonia base class contract; the generator does not invent extra events from source.",
        ExamplesIntro = "Stable examples come from Gallery ShowCase and source view snippets. The generator only emits examples traceable to a `ShowCaseItem` and keeps no second set of hand-written examples.",
        TokenSourceLabel = "Token source:",
        TokenBoundaryLabel = "Token boundary:",
        InvariantsLabel = "Maintenance invariants:",
        AbstractAxamlFallback = "No ControlTheme template was located to generate an abstract AXAML structure. The generator does not invent AXAML nodes from semantic parts; refer to Template Parts, theme files and the source index.",
        CompositionFallback = "This control is expressed directly by the public control and its ControlTheme template, with no extra runtime composition layer.",
        SourceOverviewLinkFormat = "- Source design doc: `{0}`",
        SourceImplementationLinkFormat = "- Implementation doc: `{0}`",
        SourceChangelogLinkFormat = "- Changelog: `{0}`",
        SourceTokenLinkFormat = "- Token doc: `{0}`",
        SourceSemanticPartLinkFormat = "- Semantic Part doc: `{0}`",
        SemanticDocLineFormat = "- Semantic structure: `./semantic-{0}.md`",
        LanguageDisplayName = "English",
        LabelSeparator = ": ",
        OtherLanguagesLabel = "Other languages",
        CurrentVersionFormat = "Current version: `{0}`",
        DocsSectionTitle = "Docs",
        FullDocsLink = "Full docs",
        FullDocsNote = "Complete docs of every control",
        SmallDocsLink = "Small docs",
        SmallDocsNote = "Overview, package and namespaces, when to use and public API of each control",
        SemanticAggregateLink = "Semantic aggregate",
        SemanticAggregateNote = "Semantic structure of every control",
        SemanticDocLinkFormat = "{0} Semantic Structure",
        SemanticDocNote = "Semantic Parts, template parts, pseudo classes and theme boundaries"
    };

    private static readonly IReadOnlyDictionary<string, LLMsLanguage> Languages =
        new Dictionary<string, LLMsLanguage>(StringComparer.Ordinal)
        {
            [Cn.Code] = Cn,
            [En.Code] = En
        };

    public static IReadOnlyList<string> SupportedCodes { get; } = ["cn", "en"];

    public static bool IsSupported(string code)
    {
        return Languages.ContainsKey(code);
    }

    public static LLMsLanguage Get(string code)
    {
        return Languages.TryGetValue(code, out var language)
            ? language
            : throw new InvalidOperationException($"Unsupported language '{code}'.");
    }

    public static string? SectionIdForTitle(LLMsLanguage language, string title)
    {
        foreach (var (id, indexTitle) in language.IndexSectionTitles)
        {
            if (string.Equals(indexTitle, title, StringComparison.Ordinal))
            {
                return id;
            }
        }

        foreach (var (id, semanticTitle) in LLMsSectionIds.SemanticTitles)
        {
            if (string.Equals(semanticTitle, title, StringComparison.Ordinal))
            {
                return id;
            }
        }

        return null;
    }
}
