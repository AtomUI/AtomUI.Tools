namespace AtomUI.Tools.LLMsGenerator.Localization;

public sealed class LLMsLanguage
{
    public required string Code { get; init; }

    /// <summary>生成标记正文，不含 blockquote 前缀 "> "。</summary>
    public required string GeneratedMarker { get; init; }

    public required string SummaryKey { get; init; }

    public required int SummaryMaxLength { get; init; }

    public required string GalleryCulture { get; init; }

    public required IReadOnlyDictionary<string, string> IndexSectionTitles { get; init; }

    /// <summary>语义文档 H1，<c>{0}</c> 为控件显示名。</summary>
    public required string SemanticTitleFormat { get; init; }

    public required string EmptySectionText { get; init; }

    public required string PackageItemHeader { get; init; }

    public required string PackageValueHeader { get; init; }

    public required string NuGetPackageLabel { get; init; }

    public required string DotNetNamespaceLabel { get; init; }

    public required string AxamlNamespaceLabel { get; init; }

    public required string GalleryPageLabel { get; init; }

    public required string StatusLabel { get; init; }

    /// <summary>事件章节兜底句，<c>{0}</c> 为控件显示名。</summary>
    public required string EventsFallbackFormat { get; init; }

    public required string ExamplesIntro { get; init; }

    public required string TokenSourceLabel { get; init; }

    public required string TokenBoundaryLabel { get; init; }

    public required string InvariantsLabel { get; init; }

    public required string AbstractAxamlFallback { get; init; }

    public required string CompositionFallback { get; init; }

    /// <summary>相关文档行，<c>{0}</c> 为相对路径。</summary>
    public required string SourceOverviewLinkFormat { get; init; }

    public required string SourceImplementationLinkFormat { get; init; }

    public required string SourceChangelogLinkFormat { get; init; }

    public required string SourceTokenLinkFormat { get; init; }

    public required string SourceSemanticPartLinkFormat { get; init; }

    /// <summary>控件文档「相关文档」中的语义结构行，<c>{0}</c> 为语言代码。</summary>
    public required string SemanticDocLineFormat { get; init; }

    /// <summary>该语言自身的显示名，用于其他语言的「其他语言」段落。</summary>
    public required string LanguageDisplayName { get; init; }

    /// <summary>标签与内容之间的分隔符（如 <c>其他语言：</c> 中的全角冒号）。</summary>
    public required string LabelSeparator { get; init; }

    public required string OtherLanguagesLabel { get; init; }

    /// <summary>产品入口的当前版本段落，<c>{0}</c> 为 latest 版本号。</summary>
    public required string CurrentVersionFormat { get; init; }

    public required string DocsSectionTitle { get; init; }

    public required string FullDocsLink { get; init; }

    public required string FullDocsNote { get; init; }

    public required string SmallDocsLink { get; init; }

    public required string SmallDocsNote { get; init; }

    public required string SemanticAggregateLink { get; init; }

    public required string SemanticAggregateNote { get; init; }

    /// <summary>版本索引 Optional 节中控件语义文档的链接文本，<c>{0}</c> 为控件显示名。</summary>
    public required string SemanticDocLinkFormat { get; init; }

    public required string SemanticDocNote { get; init; }
}
