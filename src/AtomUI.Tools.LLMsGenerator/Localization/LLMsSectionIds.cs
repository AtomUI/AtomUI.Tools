namespace AtomUI.Tools.LLMsGenerator.Localization;

public static class LLMsSectionIds
{
    public const string Overview = "overview";
    public const string Package = "package";
    public const string Usage = "usage";
    public const string Api = "api";
    public const string Events = "events";
    public const string Examples = "examples";
    public const string State = "state";
    public const string Theme = "theme";
    public const string Aot = "aot";
    public const string Source = "source";
    public const string Related = "related";

    public const string SemanticParts = "semantic-parts";
    public const string AbstractAxaml = "abstract-axaml";
    public const string Composition = "composition";
    public const string TemplateParts = "template-parts";
    public const string PseudoClasses = "pseudo-classes";
    public const string StateFlow = "state-flow";
    public const string ThemeBoundaries = "theme-boundaries";
    public const string Customization = "customization";

    public static IReadOnlyList<string> IndexOrder { get; } =
    [
        Overview,
        Package,
        Usage,
        Api,
        Events,
        Examples,
        State,
        Theme,
        Aot,
        Source,
        Related
    ];

    public static IReadOnlyList<string> SemanticOrder { get; } =
    [
        SemanticParts,
        AbstractAxaml,
        Composition,
        TemplateParts,
        PseudoClasses,
        StateFlow,
        ThemeBoundaries,
        Customization
    ];

    public static IReadOnlyDictionary<string, string> SemanticTitles { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [SemanticParts] = "Semantic Parts",
        [AbstractAxaml] = "Abstract AXAML Structure",
        [Composition] = "Composition Model",
        [TemplateParts] = "Template Parts",
        [PseudoClasses] = "Pseudo Classes",
        [StateFlow] = "State Flow",
        [ThemeBoundaries] = "Theme and Token Boundaries",
        [Customization] = "Customization Boundaries"
    };
}
