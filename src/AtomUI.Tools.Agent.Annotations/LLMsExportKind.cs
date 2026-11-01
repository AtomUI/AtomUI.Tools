namespace AtomUI.Tools.Agent;

/// <summary>The kind of an exported component.</summary>
public enum LLMsExportKind
{
    /// <summary>A control usable directly in AXAML.</summary>
    Control,

    /// <summary>Only used as a child item of another control.</summary>
    Item,

    /// <summary>A code-call-oriented entry point.</summary>
    Service,

    /// <summary>Only provides attached properties or static helpers.</summary>
    Helper
}
